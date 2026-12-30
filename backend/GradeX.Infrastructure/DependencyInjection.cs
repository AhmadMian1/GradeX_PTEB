using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Infrastructure.Email;
using GradeX.Infrastructure.Persistence;
using GradeX.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GradeX.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SecurityOptions>().BindConfiguration(SecurityOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IValidateOptions<SecurityOptions>, SecurityOptionsValidator>();
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.Section);
        services.AddSingleton(TimeProvider.System);

        services.AddDbContext<GradeXDbContext>((_, options) => options.UseSqlServer(
            configuration.GetConnectionString("GradeX")
            ?? throw new InvalidOperationException("Connection string 'GradeX' is not configured.")));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<GradeXDbContext>());
        services.AddScoped<DatabaseInitializer>();

        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddScoped<Application.Features.Users.IUserActivity, UserActivity>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<ITotpService, TotpService>();
        services.AddSingleton<ISecretProtector, SecretProtector>();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
        services.AddHostedService(sp => sp.GetRequiredService<EmailQueue>());
        services.AddHostedService<SessionCleanupService>();
        services.AddSingleton<IDocumentStorage, Documents.EncryptedDocumentStorage>();
        services.AddSingleton<ITableReader, Documents.TableReader>();
        services.AddSingleton<Documents.ExtractionWorker>();
        services.AddSingleton<IExtractionQueue>(sp => sp.GetRequiredService<Documents.ExtractionWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<Documents.ExtractionWorker>());
        services.AddSingleton<Documents.AnswerKeyWorker>();
        services.AddSingleton<IAnswerKeyReadingQueue>(sp => sp.GetRequiredService<Documents.AnswerKeyWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<Documents.AnswerKeyWorker>());
        services.AddSingleton<Documents.AnswerBookWorker>();
        services.AddSingleton<IScanProcessingQueue>(sp => sp.GetRequiredService<Documents.AnswerBookWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<Documents.AnswerBookWorker>());
        services.AddSingleton<Documents.EvaluationWorker>();
        services.AddSingleton<IEvaluationQueue>(sp => sp.GetRequiredService<Documents.EvaluationWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<Documents.EvaluationWorker>());
        services.AddSingleton<Documents.CheckingPaperWorker>();
        services.AddSingleton<ICheckingPaperQueue>(sp => sp.GetRequiredService<Documents.CheckingPaperWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<Documents.CheckingPaperWorker>());
        services.AddSingleton<Documents.CheckingWorker>();
        services.AddSingleton<ICheckingQueue>(sp => sp.GetRequiredService<Documents.CheckingWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<Documents.CheckingWorker>());
        return services;
    }
}
