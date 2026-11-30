using System.Text;

namespace StiVoting.Data;

/// <summary>
/// Minimal reader for old Excel 97–2003 (.xls) files: returns the text of the first worksheet.
/// Built-in only (no NuGet packages). Reads the compound file container, then the BIFF8 records
/// for shared strings, text, numbers and formula results.
/// </summary>
public static class XlsReader
{
    public static List<List<string>> Read(byte[] file)
    {
        byte[] wb;
        try { wb = ReadStream(file, "Workbook") ?? ReadStream(file, "Book") ?? throw new Exception(); }
        catch { throw new ApiError(400, "This .xls file couldn't be read. Open it in Excel, choose File → Save As → Excel Workbook (.xlsx), and import that."); }
        try { return ParseBiff(wb); }
        catch (ApiError) { throw; }
        catch { throw new ApiError(400, "This .xls file couldn't be read. Open it in Excel, choose File → Save As → Excel Workbook (.xlsx), and import that."); }
    }

    // ---------------- Compound File (OLE2) container ----------------
    static byte[]? ReadStream(byte[] f, string name)
    {
        if (f.Length < 512 || BitConverter.ToUInt64(f, 0) != 0xE11AB1A1E011CFD0) throw new Exception("not cfb");
        int secSize = 1 << BitConverter.ToUInt16(f, 0x1E);
        int miniSize = 1 << BitConverter.ToUInt16(f, 0x20);
        int firstDir = BitConverter.ToInt32(f, 0x30);
        uint cutoff = BitConverter.ToUInt32(f, 0x38);
        int firstMiniFat = BitConverter.ToInt32(f, 0x3C);
        int firstDifat = BitConverter.ToInt32(f, 0x44);
        int numDifat = BitConverter.ToInt32(f, 0x48);

        int Off(int sec) => 512 + sec * secSize;

        // FAT sector list from the header DIFAT and any extra DIFAT sectors.
        var fatSecs = new List<int>();
        for (int i = 0; i < 109; i++) { int s = BitConverter.ToInt32(f, 0x4C + i * 4); if (s >= 0) fatSecs.Add(s); }
        int d = firstDifat;
        for (int n = 0; n < numDifat && d >= 0; n++)
        {
            int per = secSize / 4 - 1;
            for (int i = 0; i < per; i++) { int s = BitConverter.ToInt32(f, Off(d) + i * 4); if (s >= 0) fatSecs.Add(s); }
            d = BitConverter.ToInt32(f, Off(d) + per * 4);
        }
        var fat = new List<int>();
        foreach (var s in fatSecs)
            for (int i = 0; i < secSize / 4 && Off(s) + i * 4 + 4 <= f.Length; i++) fat.Add(BitConverter.ToInt32(f, Off(s) + i * 4));

        byte[] Chain(int start, long? size = null)
        {
            using var ms = new MemoryStream();
            int s = start, guard = 0;
            while (s >= 0 && s < fat.Count && guard++ < fat.Count + 1)
            {
                int o = Off(s);
                ms.Write(f, o, Math.Min(secSize, f.Length - o));
                s = fat[s];
            }
            var all = ms.ToArray();
            return size is long n && n < all.Length ? all[..(int)n] : all;
        }

        var dir = Chain(firstDir);
        byte[]? root = null;
        for (int e = 0; e * 128 + 128 <= dir.Length; e++)
        {
            int o = e * 128;
            int nameLen = BitConverter.ToUInt16(dir, o + 0x40);
            byte type = dir[o + 0x42];
            if (nameLen < 2 || type == 0) continue;
            var entryName = Encoding.Unicode.GetString(dir, o, nameLen - 2);
            int start = BitConverter.ToInt32(dir, o + 0x74);
            long size = BitConverter.ToUInt32(dir, o + 0x78);
            if (type == 5) { root = Chain(start, size); continue; }
            if (type != 2 || !entryName.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            if (size >= cutoff) return Chain(start, size);

            // Small stream: stored in the mini stream.
            var miniFatBytes = firstMiniFat >= 0 ? Chain(firstMiniFat) : Array.Empty<byte>();
            if (root == null) root = Chain(BitConverter.ToInt32(dir, 0x74), BitConverter.ToUInt32(dir, 0x78));
            using var ms = new MemoryStream();
            int m = start, guard = 0;
            while (m >= 0 && m * 4 + 4 <= miniFatBytes.Length && guard++ < 1_000_000)
            {
                ms.Write(root, m * miniSize, Math.Min(miniSize, root.Length - m * miniSize));
                m = BitConverter.ToInt32(miniFatBytes, m * 4);
            }
            var all = ms.ToArray();
            return size < all.Length ? all[..(int)size] : all;
        }
        return null;
    }

    // ---------------- BIFF8 workbook stream ----------------
    record Rec(int Type, int Pos, int Len);

    static List<List<string>> ParseBiff(byte[] b)
    {
        var recs = new List<Rec>();
        for (int p = 0; p + 4 <= b.Length;)
        {
            int type = BitConverter.ToUInt16(b, p), len = BitConverter.ToUInt16(b, p + 2);
            if (p + 4 + len > b.Length) break;
            recs.Add(new Rec(type, p + 4, len));
            p += 4 + len;
        }

        // Shared strings and the first worksheet's offset.
        var sst = new List<string>();
        int sheetOffset = -1;
        for (int i = 0; i < recs.Count; i++)
        {
            var r = recs[i];
            if (r.Type == 0x0085 && sheetOffset < 0 && b[r.Pos + 5] == 0) sheetOffset = BitConverter.ToInt32(b, r.Pos);
            if (r.Type == 0x00FC)
            {
                var segs = new List<(int pos, int len)> { (r.Pos, r.Len) };
                for (int j = i + 1; j < recs.Count && recs[j].Type == 0x003C; j++) segs.Add((recs[j].Pos, recs[j].Len));
                sst = ReadSst(b, segs);
            }
            if (r.Type == 0x000A) break; // end of workbook globals
        }
        if (sheetOffset < 0) throw new ApiError(400, "The workbook has no worksheets.");

        var cells = new SortedDictionary<int, SortedDictionary<int, string>>();
        void Put(int row, int col, string v)
        {
            if (!cells.TryGetValue(row, out var line)) cells[row] = line = new();
            line[col] = v;
        }
        (int row, int col)? pendingFormula = null;

        int start = recs.FindIndex(x => x.Pos - 4 == sheetOffset);
        if (start < 0) throw new Exception("sheet not found");
        for (int i = start + 1; i < recs.Count; i++)
        {
            var r = recs[i];
            int p = r.Pos;
            switch (r.Type)
            {
                case 0x000A: i = recs.Count; break; // EOF of this sheet
                case 0x00FD: // LABELSST
                    { int idx = BitConverter.ToInt32(b, p + 6); Put(Row(b, p), Col(b, p), idx < sst.Count ? sst[idx] : ""); break; }
                case 0x0204: // LABEL
                    { int n = BitConverter.ToUInt16(b, p + 6); Put(Row(b, p), Col(b, p), Chars(b, p + 9, n, (b[p + 8] & 1) != 0)); break; }
                case 0x0203: // NUMBER
                    Put(Row(b, p), Col(b, p), Num(BitConverter.ToDouble(b, p + 6))); break;
                case 0x027E: // RK
                    Put(Row(b, p), Col(b, p), Num(Rk(BitConverter.ToUInt32(b, p + 6)))); break;
                case 0x00BD: // MULRK
                    {
                        int row = Row(b, p), first = Col(b, p), count = (r.Len - 6) / 6;
                        for (int k = 0; k < count; k++) Put(row, first + k, Num(Rk(BitConverter.ToUInt32(b, p + 4 + k * 6 + 2))));
                        break;
                    }
                case 0x0006: // FORMULA
                    {
                        int row = Row(b, p), col = Col(b, p);
                        bool special = b[p + 12] == 0xFF && b[p + 13] == 0xFF;
                        if (!special) Put(row, col, Num(BitConverter.ToDouble(b, p + 6)));
                        else if (b[p + 6] == 0) pendingFormula = (row, col); // text result comes in STRING
                        else if (b[p + 6] == 1) Put(row, col, b[p + 8] != 0 ? "TRUE" : "FALSE");
                        break;
                    }
                case 0x0207: // STRING (text result of the formula before it)
                    if (pendingFormula is var (fr, fc))
                    {
                        int n = BitConverter.ToUInt16(b, p);
                        Put(fr, fc, Chars(b, p + 3, n, (b[p + 2] & 1) != 0));
                        pendingFormula = null;
                    }
                    break;
            }
        }

        var rows = new List<List<string>>();
        int last = cells.Count == 0 ? -1 : cells.Keys.Max();
        for (int rr = 0; rr <= last; rr++)
        {
            var line = new List<string>();
            if (cells.TryGetValue(rr, out var c))
                for (int cc = 0; cc <= c.Keys.Max(); cc++) line.Add(c.TryGetValue(cc, out var v) ? v : "");
            rows.Add(line);
        }
        return rows;
    }

    static int Row(byte[] b, int p) => BitConverter.ToUInt16(b, p);
    static int Col(byte[] b, int p) => BitConverter.ToUInt16(b, p + 2);

    static string Chars(byte[] b, int p, int n, bool wide) =>
        wide ? Encoding.Unicode.GetString(b, p, Math.Min(n * 2, b.Length - p)) : Encoding.Latin1.GetString(b, p, Math.Min(n, b.Length - p));

    static double Rk(uint rk)
    {
        double v = (rk & 2) != 0 ? (int)rk >> 2 : BitConverter.Int64BitsToDouble((long)(rk & 0xFFFFFFFC) << 32);
        return (rk & 1) != 0 ? v / 100 : v;
    }

    static string Num(double d) =>
        d == Math.Floor(d) && Math.Abs(d) < 1e15 ? d.ToString("0", System.Globalization.CultureInfo.InvariantCulture) : d.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Shared string table, which may continue across CONTINUE records.</summary>
    static List<string> ReadSst(byte[] b, List<(int pos, int len)> segs)
    {
        int seg = 0, p = segs[0].pos;
        int End() => segs[seg].pos + segs[seg].len;
        bool Next() { if (seg + 1 >= segs.Count) return false; seg++; p = segs[seg].pos; return true; }
        void Ensure(int need) { while (p + need > End() && p >= End()) if (!Next()) throw new Exception("sst"); }
        byte U8() { Ensure(1); return b[p++]; }
        int U16() { var lo = U8(); var hi = U8(); return lo | hi << 8; }
        int U32() => U16() | U16() << 16;
        void Skip(long n) { while (n > 0) { if (p >= End() && !Next()) return; int k = (int)Math.Min(n, End() - p); p += k; n -= k; } }

        int total = U32(); int unique = U32();
        var list = new List<string>(Math.Min(unique, 100_000));
        for (int s = 0; s < unique; s++)
        {
            int count = U16(); byte flags = U8();
            bool wide = (flags & 1) != 0;
            int runs = (flags & 8) != 0 ? U16() : 0;
            int ext = (flags & 4) != 0 ? U32() : 0;
            var sb = new StringBuilder(count);
            while (sb.Length < count)
            {
                if (p >= End()) { if (!Next()) break; wide = (b[p++] & 1) != 0; } // continued text restarts with a flags byte
                int avail = wide ? (End() - p) / 2 : End() - p;
                int take = Math.Min(count - sb.Length, avail);
                sb.Append(Chars(b, p, take, wide));
                p += take * (wide ? 2 : 1);
            }
            list.Add(sb.ToString());
            Skip(runs * 4L + ext);
        }
        _ = total;
        return list;
    }
}
