using GradeX.Domain.Academics;

namespace GradeX.Application.Common;

/// <summary>Keeps original documents outside the database and the web root. Keys are opaque.</summary>
public interface IDocumentStorage
{
    Task<string> SaveAsync(byte[] content, CancellationToken ct);
    Task<byte[]> ReadAsync(string key, CancellationToken ct);
    void Delete(string key);
}

public sealed record DocumentInfo(string ContentType, int PageCount);

/// <summary>Opens uploaded PDF and image files.</summary>
public interface IDocumentInspector
{
    /// <summary>Recognizes the format from the content, never from the name. Throws a <see cref="BusinessRuleException"/> for anything unusable.</summary>
    DocumentInfo Inspect(byte[] content);
    /// <summary>One page as a PNG image. Pages count from 1.</summary>
    byte[] RenderPage(byte[] content, string contentType, int page);
}

public sealed record TextLine(string Text, double Confidence);
public sealed record TextPage(int Number, bool IsScanned, IReadOnlyList<TextLine> Lines);
public sealed record DocumentText(string Engine, IReadOnlyList<TextPage> Pages);

/// <summary>
/// Turns a document into lines of text. The built-in provider runs on this server, so no question paper leaves it.
/// Register another implementation to use a different OCR engine.
/// </summary>
public interface ITextRecognizer
{
    Task<DocumentText> ReadAsync(byte[] content, string contentType, CancellationToken ct);
}

public sealed record ReadField(PaperField Field, string Value, double Confidence, int? Page, string Evidence);
public sealed record ReadQuestion(string Number, string Text, AnswerType AnswerType, decimal Marks, string? ChoiceGroup, bool IsCompulsory, int? AttemptCount,
    int Page, double Confidence, string? ReviewReason, IReadOnlyList<ReadQuestion> Children);
public sealed record ReadPart(string Title, string? Instructions, decimal Marks, int? AttemptCount, IReadOnlyList<ReadQuestion> Questions);

/// <summary>Finds examination details and questions in recognized text. It only suggests; a person confirms.</summary>
public interface IPaperInterpreter
{
    IReadOnlyList<ReadField> ReadFields(DocumentText text);
    IReadOnlyList<ReadPart> ReadQuestions(DocumentText text);
}

/// <summary>A question of the paper an answer key is read for. Number is the full number, such as "2(a)(i)".</summary>
public sealed record KeyQuestion(int Id, string Number, AnswerType AnswerType);
/// <summary>What the key file says for one question. Note says why the reading is unsure.</summary>
public sealed record KeyAnswerReading(int QuestionId, string Text, decimal? NumericalAnswer, string? Unit, double Confidence, int Page, string? Note);

/// <summary>Finds the answer to each question in the recognized text of an official answer key. It only suggests; a person confirms.</summary>
public interface IAnswerKeyInterpreter
{
    IReadOnlyList<KeyAnswerReading> ReadAnswers(DocumentText text, IReadOnlyList<KeyQuestion> questions);
}

/// <summary>Wakes the background worker that reads uploaded answer key files.</summary>
public interface IAnswerKeyReadingQueue
{
    void Notify();
}

/// <summary>Wakes the background worker that reads uploaded papers.</summary>
public interface IExtractionQueue
{
    void Notify();
}

/// <summary>Reads the first sheet of a CSV or Excel file as records with their line numbers, blank ones left out.</summary>
public interface ITableReader
{
    List<(int Line, List<string> Fields)> Read(byte[] content);
}
