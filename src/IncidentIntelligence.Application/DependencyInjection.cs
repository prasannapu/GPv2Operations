using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Analysis;
using IncidentIntelligence.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentIntelligence.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        Action<DatasetOptions>? configureDataset = null,
        Action<PlaybookLibraryOptions>? configurePlaybookLibrary = null)
    {
        var options = new DatasetOptions();
        configureDataset?.Invoke(options);

        var playbookOptions = new PlaybookLibraryOptions();
        configurePlaybookLibrary?.Invoke(playbookOptions);

        services.AddSingleton(options);
        services.AddSingleton(playbookOptions);
        services.AddSingleton<InvestigationPlaybookLibrary>();
        services.AddSingleton<IInvestigationPlaybookLibrary>(
            serviceProvider => serviceProvider.GetRequiredService<InvestigationPlaybookLibrary>());
        services.AddSingleton<IInvestigationPlaybookLibraryInitializer>(
            serviceProvider => serviceProvider.GetRequiredService<InvestigationPlaybookLibrary>());
        services.AddSingleton<IAnalysisCache, AnalysisCache>();
        services.AddScoped<IInvestigationPlaybookSourceInitializer, InvestigationPlaybookSourceInitializer>();

        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IIncidentQueryService, IncidentQueryService>();
        services.AddScoped<IAutomationDiscoveryService, AutomationDiscoveryService>();
        services.AddScoped<IClusteringService, ClusteringService>();
        services.AddScoped<IExecutiveInsightsService, ExecutiveInsightsService>();
        services.AddScoped<ISupportIntelligenceService, SupportIntelligenceService>();
        services.AddScoped<ICopilotService, CopilotService>();
        services.AddScoped<IInsightPipelineService, InsightPipelineService>();
        services.AddScoped<IDatasetService, DatasetService>();
        services.AddScoped<IOperationsIntelligenceService, OperationsIntelligenceService>();
        services.AddScoped<IKnowledgeArticleService, KnowledgeArticleService>();
        return services;
    }
}
