using GradeX.Domain.Scanning;

namespace GradeX.Application.Common;

/// <summary>One page of a scanned file. Pages count from 1; an image file has one page.</summary>
public sealed record ScanPageSource(byte[] Content, string ContentType, int Page);

/// <summary>What a page analysis found. Measures are kept so a reviewer can see why a page was classified as it was.</summary>
public sealed record PageReading(
    int Sequence,
    PageContent Content,
    /// <summary>0 to 1: how sure the analysis is of <see cref="Content"/>.</summary>
    double Confidence,
    /// <summary>Share of the writing area that carries handwriting, 0 to 1.</summary>
    double InkCoverage,
    double Sharpness,
    double Contrast,
    Readability Readability,
    /// <summary>0, 90, 180 or 270: how far the page is turned from upright, when that can be seen.</summary>
    int RotationDegrees,
    bool IsDamaged,
    /// <summary>Perceptual fingerprint, hex encoded, for finding a sheet scanned twice.</summary>
    string Fingerprint,
    /// <summary>The earlier page this one looks identical to.</summary>
    int? DuplicateOfSequence,
    bool LooksLikeCover,
    string? Note,
    byte[] Thumbnail,
    /// <summary>The barcode on an inside page, as decoded.</summary>
    string? Barcode = null);

/// <summary>
/// The serial number read from the barcode. It names only the physical book. <see cref="Printed"/> is the number printed under
/// the barcode, read by OCR on its own, when it could be read.
/// </summary>
public sealed record BarcodeReading(string? Value, double Confidence, string? Format, int? PageSequence, byte[]? Image, string Evidence,
    string? Printed = null, double PrintedConfidence = 0);

public sealed record CoverFieldReading(CoverField Field, string? Value, double Confidence, string Evidence, byte[]? Image);

/// <summary>
/// The candidate's name, read only on front pages printed with a "Candidate's Name" row. Kept apart from <see cref="AnswerBookReading.Cover"/>
/// so answer-book scanning, which identifies candidates by roll number, is not changed by it.
/// </summary>
public sealed record NameReading(string? Value, double Confidence, string Evidence, bool HasNameRow);

public sealed record AnswerBookReading(
    string Engine,
    IReadOnlyList<PageReading> Pages,
    BarcodeReading Barcode,
    /// <summary>The page the cover was found on, or null when no page looks like the cover.</summary>
    int? CoverSequence,
    IReadOnlyList<CoverFieldReading> Cover,
    NameReading? CandidateName = null);

/// <summary>
/// Reads a scanned answer book: the barcode, the handwritten cover fields and the state of every page. It only suggests;
/// uncertain results go to a person. The built-in provider runs on this server, so no answer book leaves it.
/// </summary>
public interface IAnswerBookReader
{
    /// <summary>The most pages one answer book may have.</summary>
    int MaximumPages { get; }
    /// <summary>Like <see cref="IDocumentInspector.Inspect"/>, with the page limit of an answer book.</summary>
    DocumentInfo Inspect(byte[] content);
    /// <summary>Like <see cref="Inspect"/> for a stack of first pages or a pile of answer pages of many books, which may have more pages.</summary>
    DocumentInfo InspectPile(byte[] content);
    /// <summary>Cover: the page known to be the first page (scanned on its own in step 1), counted from 1. Otherwise the reader looks for it.</summary>
    Task<AnswerBookReading> ReadAsync(IReadOnlyList<ScanPageSource> pages, CancellationToken ct, int? cover = null);
    /// <summary>The barcode printed on each page, or null where none, or more than one, could be read. Used to sort a pile of answer pages.</summary>
    Task<IReadOnlyList<string?>> ReadPageBarcodesAsync(IReadOnlyList<ScanPageSource> pages, CancellationToken ct);
}

/// <summary>Wakes the background worker that processes scanned answer books.</summary>
public interface IScanProcessingQueue
{
    void Notify();
}
