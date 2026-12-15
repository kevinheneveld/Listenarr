/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */
using Listenarr.Infrastructure.HostedServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Listenarr.Infrastructure.DependencyInjection.Workers;

internal static class WorkerRegistrationExtensions
{
    public static IServiceCollection AddScanQueueService(this IServiceCollection services)
    {
        services.AddSingleton<IScanQueueService, ScanQueueService>();
        return services;
    }

    public static IServiceCollection AddUnmatchedScanWorker(this IServiceCollection services)
    {
        AddHostedProcessor<UnmatchedScanProcessor, IUnmatchedScanProcessor, UnmatchedScanBackgroundService>(services);
        return services;
    }

    public static IServiceCollection AddFeatureWorkers(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScanQueueService();
        services.AddLibraryMoveAndScanWorkers();

        AddHostedProcessor<ImageCacheCleanupProcessor, IImageCacheCleanupProcessor, ImageCacheCleanupService>(services);
        AddHostedProcessor<DownloadMonitorProcessor, IDownloadMonitorProcessor, DownloadMonitorService>(services);
        AddHostedProcessor<DirectDownloadProcessor, IDirectDownloadProcessor, DirectDownloadService>(services);
        AddHostedProcessor<MovedDownloadCleanupProcessor, IMovedDownloadCleanupProcessor, MovedDownloadCleanupService>(services);
        services.AddHostedService<Listenarr.Infrastructure.Downloads.Cleanup.DownloadHistoryRetentionService>();

        AddProcessor<QueueMonitorProcessor, IQueueMonitorProcessor>(services);
        services.AddHostedService<QueueMonitorService>();

        services.AddSingleton<Listenarr.Application.Audiobooks.Verification.Contracts.IVerificationJobPersistence,
            Listenarr.Infrastructure.HostedServices.Verification.VerificationJobPersistence>();
        services.AddHostedService<Listenarr.Infrastructure.HostedServices.Verification.LibraryVerificationBackgroundService>();

        AddHostedProcessor<AutomaticSearchProcessor, IAutomaticSearchProcessor, AutomaticSearchService>(services);
        // Manual per-book "search now" rides the same processor instance.
        services.AddSingleton<IAutomaticSearchInvoker>(sp => (AutomaticSearchProcessor)sp.GetRequiredService<IAutomaticSearchProcessor>());
        // On-demand wanted-list batches (Wanted page "Search All / Search Filtered").
        services.AddSingleton<IWantedSearchQueue, Listenarr.Application.Search.WantedSearch.WantedSearchQueueService>();
        services.AddHostedService<WantedSearchBackgroundService>();
        // "Organize library" apply: rows are validated in the request and handed to the move queue here.
        services.AddSingleton<Listenarr.Application.Audiobooks.Organizing.IOrganizeApplyBatch, Listenarr.Application.Audiobooks.Organizing.OrganizeApplyBatchService>();
        services.AddHostedService<Listenarr.Infrastructure.HostedServices.Library.OrganizeApplyBackgroundService>();
        AddHostedProcessor<AuthorMonitoringProcessor, IAuthorMonitoringProcessor, AuthorMonitoringBackgroundService>(services);
        AddHostedProcessor<SeriesMonitoringProcessor, ISeriesMonitoringProcessor, SeriesMonitoringBackgroundService>(services);
        AddHostedProcessor<FfmpegInstallProcessor, IFfmpegInstallProcessor, FfmpegInstallBackgroundService>(services);
        AddHostedProcessor<MetadataRescanProcessor, IMetadataRescanProcessor, MetadataRescanService>(services);
        AddHostedProcessor<
            Listenarr.Infrastructure.HostedServices.Metadata.MetadataAutoBackfillProcessor,
            Listenarr.Infrastructure.HostedServices.Metadata.IMetadataAutoBackfillProcessor,
            Listenarr.Infrastructure.HostedServices.Metadata.MetadataAutoBackfillService>(services);
        services.AddSingleton<DownloadProcessingJobProcessor>();
        services.AddSingleton<IDownloadImportProcessor>(provider =>
            provider.GetRequiredService<DownloadProcessingJobProcessor>());
        services.AddHostedService(provider =>
            provider.GetRequiredService<DownloadProcessingJobProcessor>());

        // Retention cleanup gets its own worker so importing files and pruning old
        // terminal processing-job rows remain separate durable responsibilities.
        AddHostedProcessor<
            DownloadProcessingJobCleanupProcessor,
            IDownloadProcessingJobCleanupProcessor,
            DownloadProcessingJobCleanupService>(services);

        services.AddUnmatchedScanWorker();
        AddHostedProcessor<
            Listenarr.Infrastructure.HostedServices.Catalog.SeriesCatalogBackfillProcessor,
            Listenarr.Infrastructure.HostedServices.Catalog.ISeriesCatalogBackfillProcessor,
            Listenarr.Infrastructure.HostedServices.Catalog.SeriesCatalogBackfillService>(services);
        return services;
    }

    // Shared by the normal host and isolated library lifecycle tests. The scan
    // queue is registered by the caller even when hosted services are disabled.
    public static IServiceCollection AddLibraryMoveAndScanWorkers(this IServiceCollection services)
    {
        services.AddSingleton<IWorkerCycleRunner, WorkerCycleRunner>();
        services.AddSingleton<MoveScanHandoffRecoveryService>();
        AddProcessor<ScanJobProcessor, IScanJobProcessor>(services);
        services.AddHostedService<ScanBackgroundService>();

        services.AddSingleton<AudiobookContentMoveService>();
        AddProcessor<MoveJobProcessor, IMoveJobProcessor>(services);
        services.AddHostedService<MoveBackgroundService>();
        return services;
    }

    private static void AddProcessor<TProcessor, TContract>(IServiceCollection services)
        where TProcessor : class, TContract
        where TContract : class
    {
        services.AddSingleton<TProcessor>();
        services.AddSingleton<TContract>(provider =>
            provider.GetRequiredService<TProcessor>());
    }

    private static void AddHostedProcessor<TProcessor, TContract, THostedService>(
        IServiceCollection services)
        where TProcessor : class, TContract
        where TContract : class
        where THostedService : class, IHostedService
    {
        AddProcessor<TProcessor, TContract>(services);
        services.AddSingleton<THostedService>();
        services.AddHostedService(provider =>
            provider.GetRequiredService<THostedService>());
    }
}
