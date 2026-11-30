using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace StiVoting.Data;

/// <summary>
/// Reads the first worksheet of an Excel .xlsx file, or a .csv file, into rows of text.
/// Uses only built-in .NET (an .xlsx is a zip of XML files), so no extra packages are needed.
/// </summary>
public static class SheetReader
{
    static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static List<List<string>> Read(Stream data, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".xlsx" or ".xlsm" => ReadXlsx(data),
            ".csv" or ".txt" => ReadCsv(data),
            ".xls" => ReadXls(data),
            _ => throw new ApiError(400, "Upload an Excel (.xlsx or .xls) or CSV file."),
        };
    }

    static List<List<string>> ReadXls(Stream data)
    {
        using var ms = new MemoryStream();
        data.CopyTo(ms);
        return XlsReader.Read(ms.ToArray());
    }

    static List<List<string>> ReadXlsx(Stream data)
    {
        ZipArchive zip;
        try { zip = new ZipArchive(data, ZipArchiveMode.Read); }
        catch { throw new ApiError(400, "This file isn't a valid Excel workbook. Save it as .xlsx and try again."); }
        using (zip)
        {
            XDocument Load(string path)
            {
                var e = zip.GetEntry(path) ?? throw new ApiError(400, "This Excel file is missing parts. Re-save it as .xlsx and try again.");
                using var s = e.Open();
                return XDocument.Load(s);
            }

            // Shared strings (most text cells point into this list).
            var shared = new List<string>();
            if (zip.GetEntry("xl/sharedStrings.xml") != null)
                foreach (var si in Load("xl/sharedStrings.xml").Root!.Elements(S + "si"))
                    shared.Add(string.Concat(si.Descendants(S + "t").Select(t => t.Value)));

            // First worksheet, in the order shown in Excel.
            var wb = Load("xl/workbook.xml");
            var firstSheet = wb.Root!.Element(S + "sheets")?.Elements(S + "sheet").FirstOrDefault()
                ?? throw new ApiError(400, "The workbook has no worksheets.");
            var relId = (string?)firstSheet.Attribute(R + "id");
            var target = Load("xl/_rels/workbook.xml.rels").Root!.Elements(Pkg + "Relationship")
                .FirstOrDefault(r => (string?)r.Attribute("Id") == relId)?.Attribute("Target")?.Value ?? "worksheets/sheet1.xml";
            var sheetPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;

            var rows = new List<List<string>>();
            foreach (var row in Load(sheetPath).Descendants(S + "row"))
            {
                var cells = new List<string>();
                int next = 0;
                foreach (var c in row.Elements(S + "c"))
                {
                    int col = ColumnIndex((string?)c.Attribute("r")) ?? next;
                    while (cells.Count < col) cells.Add("");
                    cells.Add(CellText(c, shared));
                    next = col + 1;
                }
                rows.Add(cells);
            }
            return rows;
        }
    }

    static string CellText(XElement c, List<string> shared)
    {
        var type = (string?)c.Attribute("t");
        var v = c.Element(S + "v")?.Value ?? "";
        switch (type)
        {
            case "s": return int.TryParse(v, out var i) && i < shared.Count ? shared[i] : "";
            case "inlineStr": return string.Concat(c.Descendants(S + "t").Select(t => t.Value));
            case "b": return v == "1" ? "TRUE" : "FALSE";
            case "str": return v;
            default:
                // Numbers: write whole numbers without decimals/exponent (student numbers typed as numbers).
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d == Math.Floor(d) && Math.Abs(d) < 1e15)
                    return d.ToString("0", CultureInfo.InvariantCulture);
                return v;
        }
    }

    static int? ColumnIndex(string? cellRef)
    {
        if (string.IsNullOrEmpty(cellRef)) return null;
        int n = 0, k = 0;
        while (k < cellRef.Length && char.IsLetter(cellRef[k])) n = n * 26 + (char.ToUpperInvariant(cellRef[k++]) - 'A' + 1);
        return n == 0 ? null : n - 1;
    }

    static List<List<string>> ReadCsv(Stream data)
    {
        using var reader = new StreamReader(data, Encoding.UTF8, true);
        var text = reader.ReadToEnd();
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',' || ch == ';' || ch == '\t') { row.Add(cell.ToString()); cell.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = new();
            }
            else cell.Append(ch);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}
