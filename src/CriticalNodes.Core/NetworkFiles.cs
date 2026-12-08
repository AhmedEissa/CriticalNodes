using System.Globalization;
using System.Text;

namespace CriticalNodes.Core;

/// <summary>Reads and writes the original network TXT and dBASE III/IV formats.</summary>
public static class NetworkFiles
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private const int DbfFieldWidth = 5;
    private const int DbfHeaderLength = 129;
    private const int DbfRecordLength = 16;

    /// <summary>Ignores blank lines, pairs X/Y lines and supplies zero for a missing final Y.</summary>
    public static List<Node> LoadTxt(string path, double range = 100)
    {
        ValidateFinite(range, "Transmission range");
        var nodes = new List<Node>();
        double? x = null;
        int lineNumber = 0;
        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            lineNumber++;
            string text = line.Trim();
            if (text.Length == 0)
                continue;
            double value = ParseFinite(text, $"TXT line {lineNumber}");
            if (x.HasValue)
            {
                nodes.Add(new Node(nodes.Count + 1, x.Value, value, range));
                x = null;
            }
            else
                x = value;
        }
        if (x.HasValue)
            nodes.Add(new Node(nodes.Count + 1, x.Value, 0, range));
        return nodes;
    }

    /// <summary>Writes X/Y on separate lines, without serializing IDs or transmission ranges.</summary>
    public static void SaveTxt(string path, IEnumerable<Node> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        WriteAtomic(path, stream =>
        {
            using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
            foreach (Node node in nodes)
            {
                ArgumentNullException.ThrowIfNull(node);
                ValidateFinite(node.X, "Node X");
                ValidateFinite(node.Y, "Node Y");
                writer.WriteLine();
                writer.WriteLine(node.X.ToString("R", Invariant));
                writer.WriteLine(node.Y.ToString("R", Invariant));
            }
        });
    }

    /// <summary>Reads numeric NODE_X/NODE_Y/NODE_R fields and ignores deleted records.</summary>
    public static List<Node> LoadDbf(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
        if (stream.Length < 33)
            throw new InvalidDataException("The DBF header is truncated.");

        byte version = reader.ReadByte();
        if (version is not (0x03 or 0x83 or 0x04 or 0x8B))
            throw new InvalidDataException("Only legacy dBASE III/IV tables are supported.");
        reader.ReadBytes(3); // Last-update date is metadata, not part of the network.
        uint recordCount = reader.ReadUInt32();
        int headerLength = reader.ReadUInt16();
        int recordLength = reader.ReadUInt16();
        byte[] reserved = reader.ReadBytes(20);
        if (reserved[3] != 0)
            throw new InvalidDataException("Encrypted DBF tables are not supported.");
        if (headerLength < 33 || headerLength > stream.Length || recordLength < 2)
            throw new InvalidDataException("The DBF header or record length is invalid.");
        long dataEnd = headerLength + (long)recordCount * recordLength;
        // Check declared sizes before allocating records or trusting the declared count.
        if (recordCount > int.MaxValue || dataEnd > stream.Length || stream.Length - dataEnd > 1)
            throw new InvalidDataException("The DBF record count does not match the file length.");

        var fields = new Dictionary<string, DbfField>(StringComparer.OrdinalIgnoreCase);
        int offset = 1; // First byte is the record deletion flag.
        bool terminated = false;
        while (stream.Position < headerLength)
        {
            byte first = reader.ReadByte();
            if (first == 0x0D)
            {
                terminated = true;
                break;
            }
            if (stream.Position + 31 > headerLength)
                throw new InvalidDataException("A DBF field descriptor is truncated.");
            byte[] descriptor = new byte[32];
            descriptor[0] = first;
            stream.ReadExactly(descriptor.AsSpan(1));
            int nameLength = Array.IndexOf(descriptor, (byte)0, 0, 11);
            if (nameLength < 0)
                nameLength = 11;
            if (nameLength == 0 || descriptor.Take(nameLength).Any(b => b < 33 || b > 126))
                throw new InvalidDataException("A DBF field name is invalid.");
            string name = Encoding.ASCII.GetString(descriptor, 0, nameLength);
            int length = descriptor[16];
            int decimals = descriptor[17];
            if (length == 0 || offset + length > recordLength)
                throw new InvalidDataException("DBF field widths exceed the record length.");
            byte type = descriptor[11];
            if ((type is (byte)'N' or (byte)'F') && decimals >= length)
                throw new InvalidDataException("A DBF numeric field has an invalid decimal count.");
            if (!fields.TryAdd(name, new DbfField(offset, length, type)))
                throw new InvalidDataException("The DBF contains duplicate field names.");
            offset += length;
        }
        if (!terminated || offset != recordLength)
            throw new InvalidDataException("The DBF header terminator or record layout is invalid.");
        // Harbour's bundled DBFs have one zero padding byte after the terminator.
        while (stream.Position < headerLength)
            if (reader.ReadByte() != 0)
                throw new InvalidDataException("Unexpected data follows the DBF header terminator.");
        DbfField xField = RequiredNumericField(fields, "NODE_X");
        DbfField yField = RequiredNumericField(fields, "NODE_Y");
        DbfField rangeField = RequiredNumericField(fields, "NODE_R");

        var nodes = new List<Node>(); // Do not preallocate from an untrusted record count.
        byte[] record = new byte[recordLength];
        for (uint i = 0; i < recordCount; i++)
        {
            stream.ReadExactly(record);
            if (record[0] == (byte)'*')
                continue;
            if (record[0] != (byte)' ')
                throw new InvalidDataException($"DBF record {i + 1} has an invalid deletion marker.");
            double x = ReadNumeric(record, xField, $"DBF record {i + 1}, NODE_X");
            double y = ReadNumeric(record, yField, $"DBF record {i + 1}, NODE_Y");
            double range = ReadNumeric(record, rangeField, $"DBF record {i + 1}, NODE_R");
            nodes.Add(new Node(nodes.Count + 1, x, y, range));
        }
        if (stream.Position < stream.Length && reader.ReadByte() != 0x1A)
            throw new InvalidDataException("The DBF end-of-file marker is invalid.");
        return nodes;
    }

    /// <summary>Writes the original three N(5,0) fields, flooring values and rejecting overflow.</summary>
    public static void SaveDbf(string path, IEnumerable<Node> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var records = new List<string>();
        foreach (Node node in nodes)
        {
            ArgumentNullException.ThrowIfNull(node);
            records.Add(" " + FormatDbfNumber(node.X) + FormatDbfNumber(node.Y) + FormatDbfNumber(node.Range));
        }
        WriteAtomic(path, stream =>
        {
            using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
            DateTime today = DateTime.Today;
            writer.Write((byte)0x03);
            writer.Write((byte)Math.Clamp(today.Year - 1900, 0, 255));
            writer.Write((byte)today.Month);
            writer.Write((byte)today.Day);
            writer.Write((uint)records.Count);
            writer.Write((ushort)DbfHeaderLength);
            writer.Write((ushort)DbfRecordLength);
            writer.Write(new byte[20]);
            foreach (string name in new[] { "NODE_X", "NODE_Y", "NODE_R" })
            {
                byte[] descriptor = new byte[32];
                Encoding.ASCII.GetBytes(name).CopyTo(descriptor, 0);
                descriptor[11] = (byte)'N';
                descriptor[16] = DbfFieldWidth;
                writer.Write(descriptor);
            }
            writer.Write((byte)0x0D);
            foreach (string record in records)
                writer.Write(Encoding.ASCII.GetBytes(record));
            writer.Write((byte)0x1A);
        });
    }

    // Shared with ExcelExporter: same-directory rename keeps a failed export from damaging a saved file.
    internal static void WriteAtomic(string path, Action<Stream> write)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath)!;
        string temporary = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private readonly record struct DbfField(int Offset, int Length, byte Type);

    private static DbfField RequiredNumericField(Dictionary<string, DbfField> fields, string name)
    {
        if (!fields.TryGetValue(name, out DbfField field) || field.Type is not ((byte)'N' or (byte)'F'))
            throw new InvalidDataException($"The DBF must contain a numeric {name} field.");
        return field;
    }

    private static double ReadNumeric(byte[] record, DbfField field, string context)
    {
        string text = Encoding.ASCII.GetString(record, field.Offset, field.Length).Trim(' ');
        // Do not accept tabs, NULs, locale-specific separators or replacement characters.
        if (text.Any(c => !(c is >= '0' and <= '9' or '+' or '-' or '.' or 'E' or 'e')))
            throw new InvalidDataException($"{context} is not a valid number.");
        return ParseFinite(text, context);
    }

    private static double ParseFinite(string text, string context)
    {
        if (!double.TryParse(text, NumberStyles.Float, Invariant, out double value) || !double.IsFinite(value))
            throw new InvalidDataException($"{context} must contain a finite, invariant-culture number.");
        return value;
    }

    private static void ValidateFinite(double value, string context)
    {
        if (!double.IsFinite(value))
            throw new InvalidDataException($"{context} must be finite.");
    }

    private static string FormatDbfNumber(double value)
    {
        ValidateFinite(value, "DBF node value");
        double integer = Math.Floor(value);
        if (integer < -9999 || integer > 99999)
            throw new OverflowException("The floored value does not fit a legacy DBF N(5,0) field.");
        return integer.ToString("0", Invariant).PadLeft(DbfFieldWidth, ' ');
    }
}
