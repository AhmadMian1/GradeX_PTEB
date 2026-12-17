using Microsoft.Extensions.DependencyInjection;

namespace GradeX.AI;

public static class DependencyInjection
{
    /// <summary>
    /// Registration point for OCR, handwriting recognition, question mapping and evaluation services.
    /// Phase 1 defines the project boundary only; implementations arrive with the AI phases and must sit
    /// behind interfaces declared in GradeX.Application so the provider can be cloud or on-premises.
    /// </summary>
    public static IServiceCollection AddGradeXAi(this IServiceCollection services) => services;
}
