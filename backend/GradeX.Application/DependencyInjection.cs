using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Auth;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace GradeX.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        services.AddMediatR(c => c.RegisterServicesFromAssembly(assembly));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddScoped<AuditService>();
        services.AddScoped<PrivilegeGuard>();
        services.AddScoped<CredentialService>();
        services.AddScoped<SessionIssuer>();
        services.AddScoped<MfaService>();
        services.AddScoped<UserManagement>();
        services.AddScoped<Features.Candidates.RegistrationReader>();
        services.AddScoped<Features.Marking.MarkingSupport>();
        services.AddScoped<Features.Approvals.ApprovalWorkflow>();
        services.AddScoped<Features.PaperUploads.PaperFormChecker>();
        services.AddScoped<Features.Examinations.ReadinessChecker>();
        services.AddScoped<Features.Scanning.BookletVerifier>();
        services.AddScoped<Features.Scanning.ApprovalRules>();
        services.AddScoped<Features.Evaluation.EvaluationQueueing>();
        services.AddScoped<Features.Evaluation.MarkingRules>();
        services.AddScoped<Features.Results.ResultCompiler>();
        return services;
    }
}
