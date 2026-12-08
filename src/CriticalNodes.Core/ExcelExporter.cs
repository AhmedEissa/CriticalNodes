using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CriticalNodes.Core;

/// <summary>Exports a real Office Open XML workbook without an installed copy of Excel.</summary>
public static class ExcelExporter
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const int MaximumDataRows = 1_048_575; // One Excel row is reserved for the header.

    /// <summary>Refreshes analysis, then atomically saves Summary, Nodes and Connections worksheets.</summary>
    public static void Export(string path, Network network)
    {
        ArgumentNullException.ThrowIfNull(network);
        if (network.Nodes.Count > MaximumDataRows)
            throw new InvalidDataException("The network exceeds the Excel worksheet row limit.");
        foreach (Node node in network.Nodes)
        {
            RequireFinite(node.X);
            RequireFinite(node.Y);
            RequireFinite(node.Range);
        }
        RequireFinite(network.Settings.Range);
        NetworkStats stats = network.Analyze();
        List<(int A, int B)> connections = network.GetAllConnections();
        if (connections.Count > MaximumDataRows)
            throw new InvalidDataException("The connections exceed the Excel worksheet row limit.");
        Dictionary<int, Node> byId = network.Nodes.ToDictionary(node => node.Id);
        foreach ((int a, int b) in connections)
            if (!byId.ContainsKey(a) || !byId.ContainsKey(b) || a < 1 || b < 1)
                throw new InvalidDataException("Connection endpoints must be valid one-based node IDs.");

        NetworkFiles.WriteAtomic(path, stream =>
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
            WritePackageParts(zip);
            WriteWorksheet(zip, "xl/worksheets/sheet1.xml", 21, new[] { 44d, 19d }, SummaryRows(network, stats));
            WriteWorksheet(zip, "xl/worksheets/sheet2.xml", network.Nodes.Count + 1,
                new[] { 9d, 14d, 14d, 14d, 14d, 10d, 18d, 16d, 16d, 16d, 17d, 34d, 34d, 34d }, NodeRows(network.Nodes));
            WriteWorksheet(zip, "xl/worksheets/sheet3.xml", connections.Count + 1,
                new[] { 12d, 12d, 19d }, ConnectionRows(connections, byId));
        });
    }

    private static IEnumerable<XElement> SummaryRows(Network network, NetworkStats stats)
    {
        yield return Header("Metric", "Value");
        int row = 2;
        yield return Metric(row++, "Number of nodes", network.Nodes.Count);
        yield return Metric(row++, "Transmission range", network.Settings.Range, 4);
        yield return Metric(row++, "Average node degree", stats.AverageDegree, 2);
        yield return Metric(row++, "Leaf nodes", stats.LeafNodes);
        yield return Metric(row++, "Critical nodes (global)", stats.CriticalGlobal);
        yield return Metric(row++, "Non-critical nodes (global)", stats.NonCriticalGlobal);
        yield return Metric(row++, "Intermediate non-critical (global)", stats.IntermediateGlobal);
        yield return Metric(row++, "Accuracy (global)", 1, 3);
        for (int hop = 0; hop < 3; hop++)
        {
            yield return Metric(row++, $"Critical nodes ({hop + 1}-hop)", stats.Critical[hop]);
            yield return Metric(row++, $"Non-critical nodes ({hop + 1}-hop)", stats.NonCritical[hop]);
            yield return Metric(row++, $"Intermediate non-critical ({hop + 1}-hop)", stats.Intermediate[hop]);
            // The core returns percentages in 0..100; Excel percentage values are fractions.
            yield return Metric(row++, $"Accuracy ({hop + 1}-hop)", stats.Accuracy[hop] / 100, 3);
        }
    }

    private static IEnumerable<XElement> NodeRows(IEnumerable<Node> nodes)
    {
        yield return Header("ID", "X", "Y", "Range", "Connected", "Degree", "Critical (global)",
            "Critical (1-hop)", "Critical (2-hop)", "Critical (3-hop)", "Classification",
            "1-hop node IDs", "2-hop node IDs", "3-hop node IDs");
        int row = 2;
        foreach (Node node in nodes)
        {
            yield return new XElement(Spreadsheet + "row", new XAttribute("r", row),
                Number($"A{row}", node.Id), Number($"B{row}", node.X, 4), Number($"C{row}", node.Y, 4),
                Number($"D{row}", node.Range, 4), Boolean($"E{row}", node.Connected), Number($"F{row}", node.Degree),
                Boolean($"G{row}", node.Critical), Boolean($"H{row}", node.Critical1),
                Boolean($"I{row}", node.Critical2), Boolean($"J{row}", node.Critical3),
                Text($"K{row}", Classification(node)), Text($"L{row}", HopIds(node.Hop1, node.Id)),
                Text($"M{row}", HopIds(node.Hop2, node.Id)), Text($"N{row}", HopIds(node.Hop3, node.Id)));
            row++;
        }
    }

    private static IEnumerable<XElement> ConnectionRows(IEnumerable<(int A, int B)> connections, Dictionary<int, Node> byId)
    {
        yield return Header("Node A", "Node B", "Distance");
        int row = 2;
        foreach ((int a, int b) in connections)
        {
            Node first = byId[a];
            Node second = byId[b];
            double dx = Math.Abs(first.X - second.X);
            double dy = Math.Abs(first.Y - second.Y);
            double largest = Math.Max(dx, dy);
            double smallest = Math.Min(dx, dy);
            double ratio = largest == 0 ? 0 : smallest / largest;
            double distance = largest == 0 ? 0 : largest * Math.Sqrt(1 + ratio * ratio);
            yield return new XElement(Spreadsheet + "row", new XAttribute("r", row),
                Number($"A{row}", a), Number($"B{row}", b), Number($"C{row}", distance, 4));
            row++;
        }
    }

    private static XElement Metric(int row, string name, double value, int style = 0) =>
        new(Spreadsheet + "row", new XAttribute("r", row), Text($"A{row}", name), Number($"B{row}", value, style));

    private static XElement Header(params string[] names) => new(Spreadsheet + "row",
        new XAttribute("r", 1), new XAttribute("ht", 26), new XAttribute("customHeight", 1),
        names.Select((name, index) => Text($"{ColumnName(index + 1)}1", name, 1)));

    private static XElement Text(string reference, string text, int style = 0)
    {
        if (text.Length > 32_767)
            throw new InvalidDataException("A node neighborhood exceeds the Excel cell text limit.");
        return new XElement(Spreadsheet + "c", new XAttribute("r", reference), new XAttribute("s", style),
            new XAttribute("t", "inlineStr"), new XElement(Spreadsheet + "is",
                new XElement(Spreadsheet + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text)));
    }

    private static XElement Number(string reference, double value, int style = 0)
    {
        RequireFinite(value);
        return new XElement(Spreadsheet + "c", new XAttribute("r", reference), new XAttribute("s", style),
            new XAttribute("t", "n"), new XElement(Spreadsheet + "v", value.ToString("R", CultureInfo.InvariantCulture)));
    }

    private static XElement Boolean(string reference, bool value) => new(Spreadsheet + "c",
        new XAttribute("r", reference), new XAttribute("t", "b"), new XElement(Spreadsheet + "v", value ? "1" : "0"));

    private static void RequireFinite(double value)
    {
        if (!double.IsFinite(value))
            throw new InvalidDataException("An Excel numeric value must be finite.");
    }

    private static string Classification(Node node) => node.Degree == 0 ? "Isolated"
        : node.Critical ? "Critical" : node.Degree == 1 ? "Leaf" : "Intermediate";

    private static string HopIds(IEnumerable<int> ids, int ownId) =>
        string.Join(", ", ids.Where(id => id != ownId).Distinct().Order());

    private static string ColumnName(int column)
    {
        string name = "";
        while (column > 0)
        {
            column--;
            name = (char)('A' + column % 26) + name;
            column /= 26;
        }
        return name;
    }

    private static void WriteWorksheet(ZipArchive zip, string name, int rowCount, double[] widths, IEnumerable<XElement> rows)
    {
        using Stream stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        using XmlWriter writer = XmlWriter.Create(stream, XmlSettings());
        writer.WriteStartDocument(standalone: true);
        writer.WriteStartElement("worksheet", Spreadsheet.NamespaceName);
        string dimension = $"A1:{ColumnName(widths.Length)}{rowCount}";
        new XElement(Spreadsheet + "dimension", new XAttribute("ref", dimension)).WriteTo(writer);
        new XElement(Spreadsheet + "sheetViews", new XElement(Spreadsheet + "sheetView", new XAttribute("workbookViewId", 0),
            new XElement(Spreadsheet + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"),
                new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")),
            new XElement(Spreadsheet + "selection", new XAttribute("pane", "bottomLeft"),
                new XAttribute("activeCell", "A2"), new XAttribute("sqref", "A2")))).WriteTo(writer);
        new XElement(Spreadsheet + "sheetFormatPr", new XAttribute("defaultRowHeight", 18)).WriteTo(writer);
        new XElement(Spreadsheet + "cols", widths.Select((width, index) => new XElement(Spreadsheet + "col",
            new XAttribute("min", index + 1), new XAttribute("max", index + 1), new XAttribute("width", width),
            new XAttribute("customWidth", 1)))).WriteTo(writer);
        writer.WriteStartElement("sheetData", Spreadsheet.NamespaceName);
        foreach (XElement row in rows)
            row.WriteTo(writer);
        writer.WriteEndElement();
        new XElement(Spreadsheet + "autoFilter", new XAttribute("ref", dimension)).WriteTo(writer);
        new XElement(Spreadsheet + "pageMargins", new XAttribute("left", 0.3), new XAttribute("right", 0.3),
            new XAttribute("top", 0.5), new XAttribute("bottom", 0.5), new XAttribute("header", 0.2), new XAttribute("footer", 0.2)).WriteTo(writer);
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WritePackageParts(ZipArchive zip)
    {
        WriteDocument(zip, "[Content_Types].xml", new XElement(ContentTypes + "Types",
            new XElement(ContentTypes + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
            new XElement(ContentTypes + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
            Override("/xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"),
            Override("/xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"),
            Enumerable.Range(1, 3).Select(i => Override($"/xl/worksheets/sheet{i}.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))));
        WriteDocument(zip, "_rels/.rels", new XElement(PackageRelationships + "Relationships",
            Relation("rId1", "officeDocument", "xl/workbook.xml")));
        WriteDocument(zip, "xl/workbook.xml", new XElement(Spreadsheet + "workbook", new XAttribute(XNamespace.Xmlns + "r", Relationships),
            new XElement(Spreadsheet + "bookViews", new XElement(Spreadsheet + "workbookView", new XAttribute("activeTab", 0))),
            new XElement(Spreadsheet + "sheets", new[] { "Summary", "Nodes", "Connections" }.Select((name, index) =>
                new XElement(Spreadsheet + "sheet", new XAttribute("name", name), new XAttribute("sheetId", index + 1),
                    new XAttribute(Relationships + "id", $"rId{index + 1}"))))));
        WriteDocument(zip, "xl/_rels/workbook.xml.rels", new XElement(PackageRelationships + "Relationships",
            Enumerable.Range(1, 3).Select(i => Relation($"rId{i}", "worksheet", $"worksheets/sheet{i}.xml")),
            Relation("rId4", "styles", "styles.xml")));
        WriteDocument(zip, "xl/styles.xml", Styles());
    }

    private static XElement Override(string name, string type) => new(ContentTypes + "Override",
        new XAttribute("PartName", name), new XAttribute("ContentType", type));

    private static XElement Relation(string id, string type, string target) => new(PackageRelationships + "Relationship",
        new XAttribute("Id", id), new XAttribute("Type", Relationships.NamespaceName + "/" + type), new XAttribute("Target", target));

    private static XElement Styles() => new(Spreadsheet + "styleSheet",
        new XElement(Spreadsheet + "numFmts", new XAttribute("count", 1),
            new XElement(Spreadsheet + "numFmt", new XAttribute("numFmtId", 164), new XAttribute("formatCode", "0.###############"))),
        new XElement(Spreadsheet + "fonts", new XAttribute("count", 2), Font(false, "FF0F172A"), Font(true, "FFFFFFFF")),
        new XElement(Spreadsheet + "fills", new XAttribute("count", 3),
            new XElement(Spreadsheet + "fill", new XElement(Spreadsheet + "patternFill", new XAttribute("patternType", "none"))),
            new XElement(Spreadsheet + "fill", new XElement(Spreadsheet + "patternFill", new XAttribute("patternType", "gray125"))),
            new XElement(Spreadsheet + "fill", new XElement(Spreadsheet + "patternFill", new XAttribute("patternType", "solid"),
                new XElement(Spreadsheet + "fgColor", new XAttribute("rgb", "FF17365D")), new XElement(Spreadsheet + "bgColor", new XAttribute("indexed", 64))))),
        new XElement(Spreadsheet + "borders", new XAttribute("count", 1), new XElement(Spreadsheet + "border",
            new XElement(Spreadsheet + "left"), new XElement(Spreadsheet + "right"), new XElement(Spreadsheet + "top"),
            new XElement(Spreadsheet + "bottom"), new XElement(Spreadsheet + "diagonal"))),
        new XElement(Spreadsheet + "cellStyleXfs", new XAttribute("count", 1), Format(0)),
        new XElement(Spreadsheet + "cellXfs", new XAttribute("count", 5), Format(0), Format(0, header: true), Format(2), Format(10), Format(164)),
        new XElement(Spreadsheet + "cellStyles", new XAttribute("count", 1), new XElement(Spreadsheet + "cellStyle",
            new XAttribute("name", "Normal"), new XAttribute("xfId", 0), new XAttribute("builtinId", 0))));

    private static XElement Font(bool bold, string color) => new(Spreadsheet + "font",
        bold ? new XElement(Spreadsheet + "b") : null, new XElement(Spreadsheet + "sz", new XAttribute("val", 11)),
        new XElement(Spreadsheet + "color", new XAttribute("rgb", color)),
        new XElement(Spreadsheet + "name", new XAttribute("val", "Calibri")), new XElement(Spreadsheet + "family", new XAttribute("val", 2)));

    private static XElement Format(int numberFormat, bool header = false) => new(Spreadsheet + "xf",
        new XAttribute("numFmtId", numberFormat), new XAttribute("fontId", header ? 1 : 0), new XAttribute("fillId", header ? 2 : 0),
        new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyNumberFormat", 1),
        header ? new XAttribute("applyFont", 1) : null, header ? new XAttribute("applyFill", 1) : null,
        header ? new XAttribute("applyAlignment", 1) : null, header ? new XElement(Spreadsheet + "alignment",
            new XAttribute("horizontal", "left"), new XAttribute("vertical", "center")) : null);

    private static XmlWriterSettings XmlSettings() => new() { Encoding = new UTF8Encoding(false), CloseOutput = false };

    private static void WriteDocument(ZipArchive zip, string name, XElement root)
    {
        using Stream stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        using XmlWriter writer = XmlWriter.Create(stream, XmlSettings());
        new XDocument(new XDeclaration("1.0", "utf-8", "yes"), root).Save(writer);
    }
}
