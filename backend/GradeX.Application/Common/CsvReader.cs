using System.Text;

namespace GradeX.Application.Common;

/// <summary>Minimal RFC 4180 reader: commas, quoted fields, doubled quotes.</summary>
public static class CsvReader
{
    /// <summary>Returns non-blank records with the line number each one starts on.</summary>
    public static List<(int Line, List<string> Fields)> Parse(string text)
    {
        var records = new List<(int, List<string>)>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        int line = 1, start = 1;

        void EndRecord()
        {
            fields.Add(field.ToString());
            field.Clear();
            if (fields.Any(f => !string.IsNullOrWhiteSpace(f))) records.Add((start, fields));
            fields = [];
        }

        text = text.TrimStart('﻿');
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '\n') line++;
            if (quoted)
            {
                if (ch != '"') field.Append(ch);
                else if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else quoted = false;
            }
            else if (ch == '"' && field.Length == 0) quoted = true;
            else if (ch == ',') { fields.Add(field.ToString()); field.Clear(); }
            else if (ch == '\n') { EndRecord(); start = line; }
            else if (ch != '\r') field.Append(ch);
        }
        EndRecord();
        return records;
    }
}
