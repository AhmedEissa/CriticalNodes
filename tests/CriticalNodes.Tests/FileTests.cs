using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CriticalNodes.Core;

public static class FileTests
{
    public static void Run(Action<string, bool> check, string samples)
    {
        ArgumentNullException.ThrowIfNull(check);
        string temporary = Path.Combine(Path.GetTempPath(), "CriticalNodes.FileTests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        void Case(string name, Func<bool> test)
        {
            try { check("Files: " + name, test()); }
            catch (Exception exception) { check("Files: " + name + " (" + exception.GetType().Name + ")", false); }
        }
        string FindSample(string name) => Directory.EnumerateFiles(samples, "*", SearchOption.AllDirectories)
            .First(file => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase));
        try
        {
            var dbfCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["demo.dbf"] = 15, ["EXNET1.dbf"] = 14, ["net0.dbf"] = 3, ["net1.dbf"] = 7, ["net3.dbf"] = 7
            };
            foreach ((string name, int count) in dbfCounts)
            {
                Case("bundled DBF " + name, () =>
                {
                    List<Node> nodes = NetworkFiles.LoadDbf(FindSample(name));
                    return nodes.Count == count && nodes.Select(node => node.Id).SequenceEqual(Enumerable.Range(1, count))
                        && nodes.All(node => double.IsFinite(node.X) && double.IsFinite(node.Y)
                            && node.Range == (name.Equals("demo.dbf", StringComparison.OrdinalIgnoreCase) ? 175 : 100));
                });
                Case("DBF roundtrip " + name, () =>
                {
                    List<Node> nodes = NetworkFiles.LoadDbf(FindSample(name));
                    string path = Path.Combine(temporary, name);
                    NetworkFiles.SaveDbf(path, nodes);
                    return SameNodes(nodes, NetworkFiles.LoadDbf(path));
                });
            }
            Case("legacy DBF coordinates", () =>
            {
                List<Node> demo = NetworkFiles.LoadDbf(FindSample("demo.dbf"));
                List<Node> net1 = NetworkFiles.LoadDbf(FindSample("net1.dbf"));
                List<Node> net3 = NetworkFiles.LoadDbf(FindSample("net3.dbf"));
                return demo[0].X == 44 && demo[0].Y == 288 && demo[^1].X == 222 && demo[^1].Y == 278
                    && net1[^1].X == 150 && net1[^1].Y == 300 && net3[^1].Y == 50;
            });

            var txtCounts = new Dictionary<string, int>
            {
                ["complex1.txt"] = 5, ["complex2.txt"] = 5, ["complex3.txt"] = 5,
                ["demo.txt"] = 15, ["EXNET1.txt"] = 14, ["net0.txt"] = 3, ["net1.txt"] = 7
            };
            foreach ((string name, int count) in txtCounts)
                Case("bundled TXT and roundtrip " + name, () =>
                {
                    List<Node> nodes = NetworkFiles.LoadTxt(FindSample(name), 73.5);
                    string path = Path.Combine(temporary, name);
                    NetworkFiles.SaveTxt(path, nodes);
                    return nodes.Count == count && nodes.All(node => node.Range == 73.5)
                        && SameNodes(nodes, NetworkFiles.LoadTxt(path, 73.5));
                });
            string textPath = Path.Combine(temporary, "input.txt");
            Case("TXT blanks, CRLF and missing final Y", () =>
            {
                File.WriteAllText(textPath, "\r\n 1.25 \r\n\r\n -2.5\r\n \t\r\n3\r\n");
                List<Node> nodes = NetworkFiles.LoadTxt(textPath, 42);
                return nodes.Count == 2 && nodes[0].X == 1.25 && nodes[0].Y == -2.5
                    && nodes[1].Id == 2 && nodes[1].X == 3 && nodes[1].Y == 0 && nodes[1].Range == 42;
            });
            Case("empty TXT", () =>
            {
                File.WriteAllText(textPath, " \r\n\t\n");
                return NetworkFiles.LoadTxt(textPath).Count == 0;
            });
            foreach (string invalid in new[] { "words", "NaN", "Infinity", "-Infinity", "1e999", "1,2" })
                Case("reject invalid TXT " + invalid, () =>
                {
                    File.WriteAllText(textPath, "10\n" + invalid);
                    return Rejects(() => NetworkFiles.LoadTxt(textPath));
                });
            Case("TXT invariant-culture numeric precision", () =>
            {
                CultureInfo saved = CultureInfo.CurrentCulture;
                try
                {
                    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                    var nodes = new[] { new Node(7, 1.23456789012345, -2.25e-20, 100) };
                    NetworkFiles.SaveTxt(textPath, nodes);
                    return SameNodes(nodes, NetworkFiles.LoadTxt(textPath));
                }
                finally { CultureInfo.CurrentCulture = saved; }
            });
            Case("reject nonfinite external TXT range", () => Rejects(() => NetworkFiles.LoadTxt(textPath, double.NaN)));

            string dbfPath = Path.Combine(temporary, "generated.dbf");
            var source = new[] { new Node(10, 100, 100, 100), new Node(20, 200, 100, 100), new Node(30, 300, 100, 100) };
            NetworkFiles.SaveDbf(dbfPath, source);
            byte[] valid = File.ReadAllBytes(dbfPath);
            Case("DBF N(5,0) header", () => valid[0] == 3 && BitConverter.ToUInt32(valid, 4) == 3
                && BitConverter.ToUInt16(valid, 8) == 129 && BitConverter.ToUInt16(valid, 10) == 16
                && valid[48] == 5 && valid[80] == 5 && valid[112] == 5 && valid[128] == 0x0D && valid[^1] == 0x1A);
            Case("DBF flooring and signed five-character boundaries", () =>
            {
                var nodes = new[] { new Node(1, -1.25, 99999.99, 100.75), new Node(2, -9999, 0, 99999) };
                NetworkFiles.SaveDbf(dbfPath, nodes);
                List<Node> loaded = NetworkFiles.LoadDbf(dbfPath);
                return loaded[0].X == -2 && loaded[0].Y == 99999 && loaded[0].Range == 100
                    && loaded[1].X == -9999 && loaded[1].Range == 99999;
            });
            foreach (double value in new[] { 100000d, -9999.01, double.MaxValue, double.NaN, double.PositiveInfinity })
                Case("reject DBF overflow/nonfinite " + value.ToString("R", CultureInfo.InvariantCulture), () =>
                {
                    File.WriteAllText(dbfPath, "existing data");
                    bool rejected = Rejects(() => NetworkFiles.SaveDbf(dbfPath, new[] { new Node(1, value, 0, 100) }));
                    return rejected && File.ReadAllText(dbfPath) == "existing data";
                });
            Case("reject overflow in Y and Range", () =>
                Rejects(() => NetworkFiles.SaveDbf(dbfPath, new[] { new Node(1, 0, 100000, 100) }))
                && Rejects(() => NetworkFiles.SaveDbf(dbfPath, new[] { new Node(1, 0, 0, 100000) })));
            Case("failed TXT save preserves existing file", () =>
            {
                File.WriteAllText(textPath, "existing data");
                bool rejected = Rejects(() => NetworkFiles.SaveTxt(textPath,
                    new[] { new Node(1, 1, 2, 100), new Node(2, double.NaN, 2, 100) }));
                return rejected && File.ReadAllText(textPath) == "existing data"
                    && Directory.GetFiles(temporary, "*.tmp").Length == 0;
            });

            string malformedPath = Path.Combine(temporary, "malformed.dbf");
            void Malformed(string name, Action<byte[]> mutate)
            {
                Case("reject DBF " + name, () =>
                {
                    byte[] bytes = (byte[])valid.Clone();
                    mutate(bytes);
                    File.WriteAllBytes(malformedPath, bytes);
                    return Rejects(() => NetworkFiles.LoadDbf(malformedPath));
                });
            }
            Case("reject truncated DBF header", () =>
            {
                File.WriteAllBytes(malformedPath, valid[..20]);
                return Rejects(() => NetworkFiles.LoadDbf(malformedPath));
            });
            Case("reject truncated DBF record", () =>
            {
                File.WriteAllBytes(malformedPath, valid[..^2]);
                return Rejects(() => NetworkFiles.LoadDbf(malformedPath));
            });
            Malformed("untrusted huge record count", bytes => BitConverter.GetBytes(uint.MaxValue).CopyTo(bytes, 4));
            Malformed("zero header length", bytes => { bytes[8] = 0; bytes[9] = 0; });
            Malformed("header past EOF", bytes => { bytes[8] = 255; bytes[9] = 255; });
            Malformed("zero record length", bytes => { bytes[10] = 0; bytes[11] = 0; });
            Malformed("record width mismatch", bytes => bytes[10] = 17);
            Malformed("missing terminator", bytes => bytes[128] = 0);
            Malformed("missing required field", bytes => bytes[32] = (byte)'Q');
            Malformed("nonnumeric required field", bytes => bytes[43] = (byte)'C');
            Malformed("zero field width", bytes => bytes[48] = 0);
            Malformed("invalid numeric decimal count", bytes => bytes[49] = 5);
            Malformed("duplicate fields", bytes => Array.Copy(bytes, 32, bytes, 64, 11));
            Malformed("invalid deletion flag", bytes => bytes[129] = (byte)'?');
            Malformed("bad EOF marker", bytes => bytes[^1] = 0);
            Malformed("unsupported version", bytes => bytes[0] = 0x30);
            Malformed("encrypted table", bytes => bytes[15] = 1);
            foreach (string invalid in new[] { "  NaN", "1E999", "     ", " 1,25", "*****" })
                Malformed("invalid numeric field '" + invalid + "'", bytes => Encoding.ASCII.GetBytes(invalid).CopyTo(bytes, 130));
            Case("deleted rows skipped before numeric parsing and IDs renumbered", () =>
            {
                byte[] bytes = (byte[])valid.Clone();
                bytes[145] = (byte)'*';
                Encoding.ASCII.GetBytes("*****").CopyTo(bytes, 146);
                File.WriteAllBytes(malformedPath, bytes);
                List<Node> nodes = NetworkFiles.LoadDbf(malformedPath);
                return nodes.Count == 2 && nodes[0].Id == 1 && nodes[1].Id == 2 && nodes[1].X == 300;
            });
            Case("legacy zero header padding and optional EOF", () =>
            {
                byte[] padded = new byte[valid.Length + 1];
                Array.Copy(valid, 0, padded, 0, 129);
                Array.Copy(valid, 129, padded, 130, valid.Length - 129);
                padded[8] = 130;
                File.WriteAllBytes(malformedPath, padded);
                bool withEof = SameNodes(source, NetworkFiles.LoadDbf(malformedPath));
                File.WriteAllBytes(malformedPath, padded[..^1]);
                return withEof && SameNodes(source, NetworkFiles.LoadDbf(malformedPath));
            });
            Case("numeric decimal DBF input", () =>
            {
                byte[] bytes = (byte[])valid.Clone();
                bytes[49] = 2;
                Encoding.ASCII.GetBytes(" 1.25").CopyTo(bytes, 130);
                File.WriteAllBytes(malformedPath, bytes);
                return NetworkFiles.LoadDbf(malformedPath)[0].X == 1.25;
            });
            Case("DBF fields located by name, not assumed order", () =>
            {
                byte[] bytes = (byte[])valid.Clone();
                Array.Copy(valid, 96, bytes, 32, 32);
                Array.Copy(valid, 32, bytes, 96, 32);
                for (int i = 0; i < 3; i++)
                {
                    int start = 130 + i * 16;
                    Array.Copy(valid, start + 10, bytes, start, 5);
                    Array.Copy(valid, start, bytes, start + 10, 5);
                }
                File.WriteAllBytes(malformedPath, bytes);
                return SameNodes(source, NetworkFiles.LoadDbf(malformedPath));
            });
            Case("empty DBF roundtrip", () =>
            {
                NetworkFiles.SaveDbf(dbfPath, Array.Empty<Node>());
                return NetworkFiles.LoadDbf(dbfPath).Count == 0;
            });

            string xlsxPath = Path.Combine(temporary, "report.xlsx");
            var network = new Network();
            network.SetNodes(source);
            network.Settings.Range = 100;
            ExcelExporter.Export(xlsxPath, network);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Case("XLSX ZIP package, XML and relationships", () =>
            {
                using ZipArchive zip = ZipFile.OpenRead(xlsxPath);
                string[] expected = { "[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", "xl/_rels/workbook.xml.rels",
                    "xl/styles.xml", "xl/worksheets/sheet1.xml", "xl/worksheets/sheet2.xml", "xl/worksheets/sheet3.xml" };
                if (expected.Any(name => zip.GetEntry(name) is null))
                    return false;
                foreach (ZipArchiveEntry entry in zip.Entries.Where(entry => entry.FullName.EndsWith(".xml", StringComparison.Ordinal)
                    || entry.FullName.EndsWith(".rels", StringComparison.Ordinal)))
                {
                    using Stream stream = entry.Open();
                    _ = XDocument.Load(stream);
                }
                XDocument workbook = ReadXml(zip, "xl/workbook.xml");
                XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
                XDocument relationships = ReadXml(zip, "xl/_rels/workbook.xml.rels");
                return workbook.Descendants(ns + "sheet").Select(sheet => (string?)sheet.Attribute("name"))
                    .SequenceEqual(new[] { "Summary", "Nodes", "Connections" })
                    && relationships.Descendants(rel + "Relationship").All(relationship =>
                        zip.GetEntry("xl/" + (string?)relationship.Attribute("Target")) is not null);
            });
            Case("XLSX retains all 20 summary metrics as numeric values", () =>
            {
                using ZipArchive zip = ZipFile.OpenRead(xlsxPath);
                XDocument summary = ReadXml(zip, "xl/worksheets/sheet1.xml");
                XElement[] rows = summary.Descendants(ns + "row").ToArray();
                NetworkStats stats = network.Statistics();
                string[] expectedLabels = {
                    "Number of nodes", "Transmission range", "Average node degree", "Leaf nodes",
                    "Critical nodes (global)", "Non-critical nodes (global)", "Intermediate non-critical (global)", "Accuracy (global)",
                    "Critical nodes (1-hop)", "Non-critical nodes (1-hop)", "Intermediate non-critical (1-hop)", "Accuracy (1-hop)",
                    "Critical nodes (2-hop)", "Non-critical nodes (2-hop)", "Intermediate non-critical (2-hop)", "Accuracy (2-hop)",
                    "Critical nodes (3-hop)", "Non-critical nodes (3-hop)", "Intermediate non-critical (3-hop)", "Accuracy (3-hop)" };
                double[] expectedValues = { network.Nodes.Count, network.Settings.Range, stats.AverageDegree, stats.LeafNodes,
                    stats.CriticalGlobal, stats.NonCriticalGlobal, stats.IntermediateGlobal, 1,
                    stats.Critical[0], stats.NonCritical[0], stats.Intermediate[0], stats.Accuracy[0] / 100,
                    stats.Critical[1], stats.NonCritical[1], stats.Intermediate[1], stats.Accuracy[1] / 100,
                    stats.Critical[2], stats.NonCritical[2], stats.Intermediate[2], stats.Accuracy[2] / 100 };
                return rows.Length == 21 && rows.Skip(1).Select(row => row.Elements(ns + "c").First().Value).SequenceEqual(expectedLabels)
                    && rows.Skip(1).Select(row => row.Elements(ns + "c").Last()).All(cell => (string?)cell.Attribute("t") == "n")
                    && rows.Skip(1).Select(row => double.Parse(row.Elements(ns + "c").Last().Value, CultureInfo.InvariantCulture)).SequenceEqual(expectedValues)
                    && Cell(summary, ns, "B9").Value == "1" && (string?)Cell(summary, ns, "B9").Attribute("s") == "3";
            });
            Case("XLSX numeric Nodes, boolean flags and one-based Connections", () =>
            {
                using ZipArchive zip = ZipFile.OpenRead(xlsxPath);
                XDocument nodes = ReadXml(zip, "xl/worksheets/sheet2.xml");
                XDocument connections = ReadXml(zip, "xl/worksheets/sheet3.xml");
                return nodes.Descendants(ns + "row").Count() == 4 && connections.Descendants(ns + "row").Count() == 3
                    && Cell(nodes, ns, "A2").Value == "1" && Cell(nodes, ns, "B2").Value == "100"
                    && (string?)Cell(nodes, ns, "B2").Attribute("t") == "n"
                    && (string?)Cell(nodes, ns, "E2").Attribute("t") == "b"
                    && Cell(connections, ns, "A2").Value == "1" && Cell(connections, ns, "B2").Value == "2"
                    && Cell(connections, ns, "C2").Value == "100";
            });
            Case("XLSX styled headers, frozen first row and filters on every sheet", () =>
            {
                using ZipArchive zip = ZipFile.OpenRead(xlsxPath);
                return Enumerable.Range(1, 3).All(index =>
                {
                    XDocument sheet = ReadXml(zip, $"xl/worksheets/sheet{index}.xml");
                    return sheet.Descendants(ns + "row").First().Elements(ns + "c").All(cell => (string?)cell.Attribute("s") == "1")
                        && sheet.Descendants(ns + "pane").Any(pane => (string?)pane.Attribute("state") == "frozen"
                            && (string?)pane.Attribute("ySplit") == "1") && sheet.Descendants(ns + "autoFilter").Any();
                });
            });
            Case("empty network XLSX", () =>
            {
                ExcelExporter.Export(xlsxPath, new Network());
                using ZipArchive zip = ZipFile.OpenRead(xlsxPath);
                return ReadXml(zip, "xl/worksheets/sheet1.xml").Descendants(ns + "row").Count() == 21
                    && ReadXml(zip, "xl/worksheets/sheet2.xml").Descendants(ns + "row").Count() == 1
                    && ReadXml(zip, "xl/worksheets/sheet3.xml").Descendants(ns + "row").Count() == 1;
            });
        }
        finally
        {
            try { Directory.Delete(temporary, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool SameNodes(IEnumerable<Node> first, IEnumerable<Node> second) =>
        first.Select(node => (node.X, node.Y, node.Range)).SequenceEqual(second.Select(node => (node.X, node.Y, node.Range)));

    private static bool Rejects(Action action)
    {
        try { action(); return false; }
        catch (InvalidDataException) { return true; }
        catch (FormatException) { return true; }
        catch (OverflowException) { return true; }
        catch (ArgumentException) { return true; }
        catch (EndOfStreamException) { return true; }
    }

    private static XDocument ReadXml(ZipArchive zip, string path)
    {
        using Stream stream = (zip.GetEntry(path) ?? throw new InvalidDataException("Missing XLSX part: " + path)).Open();
        return XDocument.Load(stream);
    }

    private static XElement Cell(XDocument document, XNamespace ns, string reference) =>
        document.Descendants(ns + "c").Single(cell => (string?)cell.Attribute("r") == reference);
}
