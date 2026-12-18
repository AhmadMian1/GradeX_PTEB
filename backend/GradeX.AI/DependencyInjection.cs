using GradeX.AI.Documents;
using GradeX.AI.Papers;
using GradeX.AI.Scanning;
using GradeX.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace GradeX.AI;

public static class DependencyInjection
{
    /// <summary>
    /// Document reading for question papers and scanned answer books. Each service sits behind an interface of GradeX.Application, so a provider can
    /// be replaced here without touching the rest. Papers and answer books are confidential: the built-in providers never send them anywhere.
    /// </summary>
    public static IServiceCollection AddGradeXAi(this IServiceCollection services) => services
        .AddSingleton<IDocumentInspector, DocumentInspector>()
        .AddSingleton<ITextRecognizer, LocalTextRecognizer>()
        .AddSingleton<IPaperInterpreter, PaperInterpreter>()
        .AddSingleton<IAnswerBookReader, AnswerBookReader>();
}
