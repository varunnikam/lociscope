using System;
using System.Collections.Generic;
using System.Text;

namespace Lociscope
{
    public static class Csv
    {
        public static string Line(IEnumerable<string> cells)
        {
            StringBuilder b = new StringBuilder();
            bool first = true;
            foreach (string raw in cells)
            {
                string c = raw ?? "";
                if (!first) b.Append(',');
                first = false;
                if (c.IndexOfAny(new char[] { ',', '"', '\r', '\n', ';' }) >= 0)
                    b.Append('"').Append(c.Replace("\"", "\"\"")).Append('"');
                else
                    b.Append(c);
            }
            return b.ToString();
        }

        /// <summary>Reads CSV text. Also accepts ';' as the separator, which spreadsheet programs
        /// in some countries use when they save a CSV file again.</summary>
        public static List<List<string>> Parse(string text)
        {
            List<List<string>> rows = new List<List<string>>();
            if (string.IsNullOrEmpty(text)) return rows;
            if (text[0] == '\uFEFF') text = text.Substring(1);
            int end = text.IndexOfAny(new char[] { '\r', '\n' });
            string header = end < 0 ? text : text.Substring(0, end);
            char sep = header.IndexOf(';') >= 0 && header.IndexOf(',') < 0 ? ';' : ',';

            List<string> row = new List<string>();
            StringBuilder cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c != '"') cell.Append(c);
                    else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else if (c == '"' && cell.Length == 0) quoted = true;
                else if (c == sep) { row.Add(cell.ToString()); cell.Length = 0; }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString()); cell.Length = 0;
                    rows.Add(row); row = new List<string>();
                }
                else cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
