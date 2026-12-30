using GradeX.AI.Documents;
using GradeX.AI.Evaluation;
using GradeX.AI.Papers;
using GradeX.AI.Scanning;
using GradeX.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GradeX.AI;

public static class DependencyInjection
{
    /// <summary>
    /// Document reading for question papers and scanned answer books. Each service sits behind an interface of GradeX.Application, so a provider can
    /// be replaced here without touching the rest. Papers and answer books are confidential: the built-in readers never send them anywhere.
    /// The one exception, decided by PBTE, is the answer evaluator: it sends inside pages with the barcode covered, the questions, the answer key
    /// and the rubric to Claude, and only when an API key is configured.
    /// </summary>
    public static IServiceCollection AddGradeXAi(this IServiceCollection services, IConfiguration configuration) => services
        .Configure<AiOptions>(o =>
        {
            configuration.GetSection(AiOptions.Section).Bind(o);
            if (string.IsNullOrWhiteSpace(o.ApiKey)) o.ApiKey = configuration["ANTHROPIC_API_KEY"];
        })
        .AddSingleton<IAnswerEvaluator, ClaudeAnswerEvaluator>()
        .AddSingleton<IDocumentInspector, DocumentInspector>()
        .AddSingleton<ITextRecognizer, LocalTextRecognizer>()
        .AddSingleton<IPaperInterpreter, PaperInterpreter>()
        .AddSingleton<IAnswerKeyInterpreter, AnswerKeyInterpreter>()
        .AddSingleton<IAnswerBookReader, AnswerBookReader>()
        .AddSingleton<IAnonymousPageRenderer, AnonymousPageRenderer>()
        .AddSingleton<IAnswerPageImages, AnswerPageImages>();
}
