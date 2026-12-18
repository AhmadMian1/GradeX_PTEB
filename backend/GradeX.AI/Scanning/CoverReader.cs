using System.Globalization;
using System.Text.RegularExpressions;
using GradeX.Application.Common;
using GradeX.Domain.Scanning;
using SkiaSharp;
using Tesseract;

namespace GradeX.AI.Scanning;

/// <summary>
/// Reads the handwritten fields of the PBTE cover. The green print of the form is removed first, so only what the candidate
/// and the superintendent wrote is left to read. Handwriting is hard for OCR: values it is not sure of go to the operator.
/// </summary>
internal sealed partial class CoverReader(TesseractEngine engine)
{
    private const string DigitChars = "0123456789";
    private const string TextChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-/.,&() ";
    /// <summary>Share of a signature box that must carry ink for a signature to be seen.</summary>
    private const double SignatureInk = 0.01;

    public (List<CoverFieldReading> Fields, string? PrintedSerial, double PrintedSerialConfidence) Read(SKBitmap cover)
    {
        var print = CoverTemplate.FindPrint(new ScanImage(cover)) ?? CoverTemplate.Assumed(cover.Width, cover.Height);
        using var clean = ScanImage.DropPrint(cover);
        SKRectI At(SKRect reference) => CoverTemplate.Place(reference, print);

        var fields = new List<CoverFieldReading>();
        var roll = ReadRollNumber(clean, At(CoverTemplate.RollNumberBoxes));
        var words = ReadText(clean, At(CoverTemplate.Fields[CoverField.RollNumberInWords]), TextChars);
        var wordsDigits = NumberWords.ToDigits(words.Value);
        if (roll.Value is not null && wordsDigits is not null)
        {
            if (roll.Value == wordsDigits)
            {
                const string agree = "Figures and words agree.";
                roll = roll with { Confidence = Math.Max(roll.Confidence, 0.95), Evidence = $"{roll.Evidence} {agree}" };
                words = words with { Confidence = Math.Max(words.Confidence, 0.9), Evidence = $"{words.Evidence} {agree}" };
            }
            else
            {
                var disagree = $"Figures ({roll.Value}) and words ({wordsDigits}) disagree.";
                roll = roll with { Confidence = Math.Min(roll.Confidence, 0.6), Evidence = $"{roll.Evidence} {disagree}" };
                words = words with { Confidence = Math.Min(words.Confidence, 0.6), Evidence = $"{words.Evidence} {disagree}" };
            }
        }
        fields.Add(Field(CoverField.RollNumber, roll, cover, At(CoverTemplate.RollNumberBoxes)));
        fields.Add(Field(CoverField.RollNumberInWords, words, cover, At(CoverTemplate.Fields[CoverField.RollNumberInWords])));
        fields.Add(Field(CoverField.ExaminationName, ReadText(clean, At(CoverTemplate.Fields[CoverField.ExaminationName]), TextChars), cover,
            At(CoverTemplate.Fields[CoverField.ExaminationName])));
        fields.Add(Field(CoverField.ExamDate, ReadDate(clean, At(CoverTemplate.Fields[CoverField.ExamDate])), cover, At(CoverTemplate.Fields[CoverField.ExamDate])));

        var subjectArea = At(CoverTemplate.Fields[CoverField.SubjectName]);
        var (name, code) = SplitSubject(ReadText(clean, subjectArea, TextChars));
        fields.Add(Field(CoverField.SubjectName, name, cover, subjectArea));
        fields.Add(Field(CoverField.SubjectCode, code, cover, subjectArea));
        fields.Add(Field(CoverField.Technology, ReadText(clean, At(CoverTemplate.Fields[CoverField.Technology]), TextChars), cover,
            At(CoverTemplate.Fields[CoverField.Technology])));
        fields.Add(Field(CoverField.PaperType, ReadPaperType(clean, At(CoverTemplate.Fields[CoverField.PaperType])), cover, At(CoverTemplate.Fields[CoverField.PaperType])));
        foreach (var signature in new[] { CoverField.CandidateSignature, CoverField.SuperintendentSignature })
            fields.Add(Field(signature, Signature(clean, At(CoverTemplate.Fields[signature])), cover, At(CoverTemplate.Fields[signature])));
        fields.Add(Field(CoverField.MarksTable, MarksTable(clean, At(CoverTemplate.Fields[CoverField.MarksTable])), cover, At(CoverTemplate.Fields[CoverField.MarksTable])));

        var serial = Recognize(cover, At(CoverTemplate.BarcodeDigits), PageSegMode.SingleLine, DigitChars + "ABCDEFGHIJKLMNOPQRSTUVWXYZ-");
        return (fields, serial.Text.Length >= 4 ? serial.Text.Replace(" ", "") : null, serial.Confidence);
    }

    private sealed record Found(string? Value, double Confidence, string Evidence);

    private static CoverFieldReading Field(CoverField field, Found found, SKBitmap cover, SKRectI area)
    {
        using var crop = ScanImage.Crop(cover, Pad(area, 6));
        return new CoverFieldReading(field, found.Value, Math.Round(found.Confidence, 3), found.Evidence, ScanImage.Png(crop));
    }

    /// <summary>
    /// Six boxes, one digit each, read box by box so a box left empty is noticed. Each digit is read several ways and the
    /// readings vote: handwritten digits read alike every time are likely right, and disagreement lowers the confidence.
    /// </summary>
    private Found ReadRollNumber(SKBitmap clean, SKRectI boxes)
    {
        var width = boxes.Width / (float)CoverTemplate.RollNumberDigits;
        var areas = Enumerable.Range(0, CoverTemplate.RollNumberDigits).Select(i => SKRectI.Round(new SKRect(
            boxes.Left + i * width + width * 0.1f, boxes.Top + boxes.Height * 0.08f,
            boxes.Left + (i + 1) * width - width * 0.1f, boxes.Bottom - boxes.Height * 0.08f))).ToList();
        areas = [.. areas.Select(a => Isolate(clean, a))];
        var written = areas.Select(a => InkShare(clean, a) >= 0.004).ToList();
        if (!written.Contains(true)) return new Found(null, 0, "Nothing is written in the roll number boxes.");

        var votes = areas.Select(_ => new List<(char Digit, double Confidence)>()).ToList();
        for (var i = 0; i < areas.Count; i++)
        {
            if (!written[i]) continue;
            foreach (var (mode, scale) in new[] { (PageSegMode.SingleChar, 1f), (PageSegMode.SingleChar, 0.5f), (PageSegMode.SingleWord, 0.5f) })
            {
                var read = Recognize(clean, areas[i], mode, DigitChars, scale);
                if (read.Text.Length == 1) votes[i].Add((read.Text[0], read.Confidence));
            }
        }
        // The written boxes side by side, without their borders, read as one line.
        using (var strip = Strip(clean, [.. areas.Where((_, i) => written[i])]))
        {
            var line = Recognize(strip, new SKRectI(0, 0, strip.Width, strip.Height), PageSegMode.SingleLine, DigitChars, 0.5f);
            var lineDigits = line.Text.Replace(" ", "");
            var positions = Enumerable.Range(0, areas.Count).Where(i => written[i]).ToList();
            if (lineDigits.Length == positions.Count)
                for (var k = 0; k < positions.Count; k++) votes[positions[k]].Add((lineDigits[k], line.Confidence));
        }

        var digits = new char[areas.Count];
        var confidences = new double[areas.Count];
        for (var i = 0; i < areas.Count; i++)
        {
            if (!written[i] || votes[i].Count == 0) { digits[i] = '?'; continue; }
            var best = votes[i].GroupBy(v => v.Digit).Select(g => (Digit: g.Key, Count: g.Count(), Weight: g.Sum(v => v.Confidence)))
                .OrderByDescending(g => g.Count).ThenByDescending(g => g.Weight).First();
            digits[i] = best.Digit;
            // Four readings at most: agreement of all of them gives full weight.
            confidences[i] = best.Weight / best.Count * Math.Min(1, best.Count / 3.0) * (best.Count == votes[i].Count ? 1 : 0.85);
        }
        var value = new string(digits);
        var empty = written.Count(w => !w);
        if (value.Contains('?') || empty > 0)
            return new Found(value.Replace("?", ""), 0.3, empty > 0 ? $"{empty} of the boxes are empty." : $"Some boxes could not be read ({value}).");
        return new Found(value, confidences.Min(), "Each box read several ways.");
    }

    /// <summary>
    /// Narrows a box to the writing inside it. Scanning blurs the green border into grey that survives the colour filter;
    /// rows and columns that are mostly dark are that border, not writing.
    /// </summary>
    private static SKRectI Isolate(SKBitmap clean, SKRectI box)
    {
        box.Intersect(new SKRectI(0, 0, clean.Width, clean.Height));
        if (box.Width < 4 || box.Height < 4) return box;
        var dark = new bool[box.Width * box.Height];
        var columns = new int[box.Width];
        var rows = new int[box.Height];
        for (var y = 0; y < box.Height; y++)
            for (var x = 0; x < box.Width; x++)
                if (clean.GetPixel(box.Left + x, box.Top + y).Red < 150) { dark[y * box.Width + x] = true; columns[x]++; rows[y]++; }
        int left = box.Width, top = box.Height, right = -1, bottom = -1;
        for (var y = 0; y < box.Height; y++)
        {
            if (rows[y] > box.Width * 0.6) continue;
            for (var x = 0; x < box.Width; x++)
                if (dark[y * box.Width + x] && columns[x] <= box.Height * 0.6)
                {
                    left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
        }
        if (right < 0) return box;
        // Remnants of the border lie along the edges; writing sits inside.
        const int margin = 3;
        if (left < margin && right - left < box.Width / 3) return box;
        var pad = Math.Max(6, box.Height / 10);
        return SKRectI.Intersect(new SKRectI(box.Left + left - pad, box.Top + top - pad, box.Left + right + 1 + pad, box.Top + bottom + 1 + pad), box);
    }

    /// <summary>Copies the given areas next to each other with a small gap.</summary>
    private static SKBitmap Strip(SKBitmap source, IReadOnlyList<SKRectI> areas)
    {
        const int gap = 24;
        var strip = new SKBitmap(areas.Sum(a => a.Width) + gap * (areas.Count + 1), areas.Max(a => a.Height) + gap * 2);
        using var canvas = new SKCanvas(strip);
        canvas.Clear(SKColors.White);
        var x = gap;
        foreach (var area in areas)
        {
            using var piece = ScanImage.Crop(source, area);
            canvas.DrawBitmap(piece, x, gap, new SKSamplingOptions(SKFilterMode.Nearest));
            x += area.Width + gap;
        }
        return strip;
    }

    private Found ReadText(SKBitmap clean, SKRectI area, string chars)
    {
        if (InkShare(clean, area) < 0.001) return new Found(null, 0, "Nothing is written here.");
        var read = Recognize(clean, area, PageSegMode.SingleLine, chars);
        var text = Spaces().Replace(read.Text, " ").Trim(' ', '_', '.', ',', '-');
        return text.Length == 0 ? new Found(null, 0, "Something is written here but could not be read.") : new Found(text, read.Confidence, "Read from the handwriting.");
    }

    private Found ReadDate(SKBitmap clean, SKRectI area)
    {
        var read = ReadText(clean, area, DigitChars + "-/.");
        if (read.Value is null) return read;
        var match = DatePattern().Match(read.Value);
        if (match.Success)
        {
            var year = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
            if (year < 100) year += 2000;
            if (DateOnly.TryParseExact($"{match.Groups[1].Value.PadLeft(2, '0')}-{match.Groups[2].Value.PadLeft(2, '0')}-{year}", "dd-MM-yyyy",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return new Found(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), read.Confidence, $"Read as {read.Value} (day, month, year).");
        }
        return new Found(read.Value, Math.Min(read.Confidence, 0.4), $"Read as {read.Value}, which is not a date.");
    }

    private Found ReadPaperType(SKBitmap clean, SKRectI area)
    {
        if (InkShare(clean, area) < 0.002) return new Found(null, 0, "Nothing is written here.");
        var read = Recognize(clean, area, PageSegMode.SingleLine, "ABab");
        var letter = read.Text.Replace(" ", "").ToUpperInvariant();
        return letter is "A" or "B" ? new Found(letter, read.Confidence, "Read from the handwriting.")
            : new Found(null, 0, letter.Length == 0 ? "The letter could not be read." : $"Read as \"{letter}\", which is not A or B.");
    }

    private static (Found Name, Found Code) SplitSubject(Found subject)
    {
        if (subject.Value is null) return (subject, subject);
        var match = SubjectCodePattern().Matches(subject.Value).LastOrDefault();
        if (match is null) return (subject, new Found(null, 0, $"No subject code was found in \"{subject.Value}\"."));
        var code = $"{match.Groups[1].Value.ToUpperInvariant()}-{match.Groups[2].Value}";
        // The code follows the name; anything after it is a stray mark.
        var name = subject.Value[..match.Index].Trim(' ', '-', ',', '(', ')');
        return (new Found(name.Length == 0 ? null : name, name.Length == 0 ? 0 : subject.Confidence, subject.Evidence),
            new Found(code, subject.Confidence, $"Read as {match.Value.Trim()} after the subject name."));
    }

    /// <summary>Only whether something is signed. A signature is never checked for whose it is.</summary>
    private static Found Signature(SKBitmap clean, SKRectI area)
    {
        var ink = InkShare(clean, area);
        return ink >= SignatureInk ? new Found("Present", Math.Min(0.99, 0.8 + ink * 5), "Ink found in the signature space. Who signed is not checked.")
            : ink < SignatureInk / 4 ? new Found("Not found", 0.95, "The signature space is empty.")
            : new Found("Not found", 0.6, "Only a few marks are in the signature space.");
    }

    /// <summary>Marks are entered by examiners later; at scanning the table should be empty.</summary>
    private static Found MarksTable(SKBitmap clean, SKRectI area)
    {
        var ink = InkShare(clean, area);
        return ink < 0.002 ? new Found("Blank", 0.95, "No marks are written in the table.")
            : new Found("Has entries", Math.Min(0.95, 0.7 + ink * 10), "Something is written in the marks table before evaluation.");
    }

    /// <param name="scale">Tesseract reads text about 30 pixels high best; 300 dpi handwriting is often twice that.</param>
    private (string Text, double Confidence) Recognize(SKBitmap bitmap, SKRectI area, PageSegMode mode, string chars, float scale = 1)
    {
        using var full = ScanImage.Crop(bitmap, area);
        using var crop = scale == 1 ? full.Copy() : ScanImage.Resize(full, Math.Max(8, (int)(full.Width * scale)));
        // Tesseract reads best with a white border around the text.
        using var padded = new SKBitmap(crop.Width + 40, crop.Height + 40);
        using (var canvas = new SKCanvas(padded))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(crop, 20, 20, new SKSamplingOptions(SKFilterMode.Nearest));
        }
        engine.SetVariable("tessedit_char_whitelist", chars);
        using var pix = Pix.LoadFromMemory(ScanImage.Png(padded));
        using var page = engine.Process(pix, mode);
        var text = page.GetText()?.Replace('\n', ' ').Trim() ?? "";
        return (text, text.Length == 0 ? 0 : Math.Clamp(page.GetMeanConfidence(), 0, 1));
    }

    private static double InkShare(SKBitmap clean, SKRectI area)
    {
        area.Intersect(new SKRectI(0, 0, clean.Width, clean.Height));
        if (area.IsEmpty) return 0;
        long ink = 0;
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (clean.GetPixel(x, y).Red < 150) ink++;
        return (double)ink / ((long)area.Width * area.Height);
    }

    private static SKRectI Pad(SKRectI area, int by) => new(area.Left - by, area.Top - by, area.Right + by, area.Bottom + by);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
    [GeneratedRegex(@"(\d{1,2})\s*[-/.]\s*(\d{1,2})\s*[-/.]\s*(\d{2,4})")]
    private static partial Regex DatePattern();
    [GeneratedRegex(@"\b([A-Za-z]{2,6})\s*-?\s*(\d{2,4})\b")]
    private static partial Regex SubjectCodePattern();
}
