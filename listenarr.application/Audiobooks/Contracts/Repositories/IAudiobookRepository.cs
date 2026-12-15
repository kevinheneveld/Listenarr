/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
 * GNU Affero General Public License for more details.
 *
 * You should have received a copy of the GNU Affero General Public License
 * along with this program. If not, see <https://www.gnu.org/licenses/>.
 */

using Listenarr.Domain.Common;

namespace Listenarr.Application.Audiobooks.Contracts.Repositories
{
    public sealed record AudiobookPathReferenceSnapshot(
        int AudiobookId,
        string? BasePath,
        string? FilePath);

    public interface IAudiobookRepository
    {
        Task<List<Audiobook>> GetAllAsync();
        /// <summary>Path candidates in catalog title order, without audiobook metadata.</summary>
        Task<List<AudiobookPathReferenceSnapshot>> GetDestinationPathReferencesAsync(CancellationToken ct = default);
        Task<AudiobookPathReferenceSnapshot?> GetPathReferenceSnapshotAsync(
            int audiobookId,
            CancellationToken ct = default);
        Task<List<AudiobookPathReferenceSnapshot>> GetOtherPathReferenceSnapshotsAsync(
            int audiobookId,
            CancellationToken ct = default);
        Task<List<Audiobook>> GetLibraryAsync();
        Task<Dictionary<int, List<AudiobookSeriesMembership>>> GetAllSeriesMembershipsGroupedByAudiobookIdAsync(CancellationToken ct = default);
        Task<Dictionary<int, List<AudiobookExternalIdentifier>>> GetAsinIdentifiersGroupedByAudiobookIdAsync(CancellationToken ct = default);
        Task<List<Audiobook>> GetByIdsWithFilesAsync(IEnumerable<int> ids, CancellationToken ct = default);
        Task<List<Audiobook>> GetMonitoredAudiobooksForSearchAsync(DateTime cutoff, CancellationToken ct = default);
        Task NormalizeJsonColumnsAsync(CancellationToken ct = default);
        /// <summary>
        /// The region of every book's ASINs, by book and normalized ASIN. An ASIN held in several
        /// regions gives its primary identifier's.
        /// </summary>
        Task<Dictionary<(int AudiobookId, string Asin), string?>> GetAsinRegionsAsync(CancellationToken ct = default);
        Task<Audiobook?> GetByAsinAsync(string asin);
        Task<Audiobook?> GetByIsbnAsync(string isbn);
        Task<Audiobook?> GetByIdAsync(int id);
        Task<Audiobook?> GetByIdSnapshotAsync(int id, CancellationToken ct = default);
        Task<Audiobook?> GetForUpdateSnapshotAsync(int id, CancellationToken ct = default);
        Task<Audiobook?> GetForScanAsync(int id, CancellationToken ct = default);
        Task<Audiobook?> GetForScanSnapshotAsync(int id, CancellationToken ct = default);
        Task<bool> TryUpdateBasePathAsync(
            int audiobookId,
            string? expectedBasePath,
            string? newBasePath,
            CancellationToken ct = default);
        Task<bool> TryUpdateImageUrlAsync(
            int audiobookId,
            string? expectedImageUrl,
            string? newImageUrl,
            CancellationToken ct = default) => Task.FromResult(false);
        Task<string?> GetAuthorAsinByNameAsync(string name);
        Task<AuthorCacheEntry?> GetCachedAuthorByNameAsync(string name, string region);
        Task<AuthorCacheEntry?> GetCachedAuthorByAsinAsync(string asin, string region);
        Task<AuthorCacheEntry> UpsertCachedAuthorAsync(AuthorCacheEntry authorCacheEntry);
        Task<SeriesCacheEntry?> GetCachedSeriesByNameAsync(string name, string region);
        Task<SeriesCacheEntry?> GetCachedSeriesByAsinAsync(string asin, string region);
        Task<SeriesCacheEntry> UpsertCachedSeriesAsync(SeriesCacheEntry seriesCacheEntry);

        /// <summary>
        /// Cached Audible catalog summaries for the given series names, keyed by
        /// the caller's own (raw) name. Names are normalized internally with the
        /// same rules the cache rows were written with, so callers never need to
        /// know the normalization. Totals are in WORKS (logical books — multiple
        /// recordings of one book collapse via <see cref="Series.SeriesWorkKey"/>),
        /// not raw catalog entries, plus the number of distinct recording runs.
        /// Only series with a cached catalog of at least one book appear in the
        /// result; the freshest cache row wins per name.
        /// </summary>
        Task<Dictionary<string, Series.SeriesCatalogSummary>> GetSeriesCatalogSummariesAsync(IReadOnlyCollection<string> seriesNames, string region, CancellationToken ct = default);

        /// <summary>
        /// The freshest cached catalog entries (raw recordings) for one series
        /// name — the source data for edition/run grouping on the series page.
        /// </summary>
        Task<List<CachedSeriesCatalogBook>> GetSeriesCatalogEntriesAsync(string seriesName, string region, CancellationToken ct = default);
        Task<Audiobook> AddAsync(Audiobook audiobook);
        Task<bool> UpdateAsync(Audiobook audiobook);

        /// <summary>See <c>AudiobookRepository.Merge</c>: reassign losers' downloads/history/move jobs to the winner, delete the loser rows.</summary>
        Task<AudiobookMergeCounts> MergeAudiobookRowsAsync(int winnerId, IReadOnlyCollection<int> loserIds, CancellationToken ct = default);

        /// <summary>Null out the ASIN on the given rows (same-ASIN-but-different-books escape hatch).</summary>
        Task<int> ClearAsinsAsync(IReadOnlyCollection<int> audiobookIds, CancellationToken ct = default);

        /// <summary>
        /// Stamp only <see cref="Audiobook.LastSearchTime"/> without touching any
        /// other column. The automatic-search cycle iterates a snapshot loaded at
        /// cycle start, sometimes for a long time — saving the whole stale entity
        /// to bump the timestamp clobbered every concurrent change to the row
        /// (live case: a verification reset reverted minutes after it was made).
        /// </summary>
        Task SetLastSearchTimeAsync(int audiobookId, DateTime lastSearchTimeUtc);

        /// <summary>
        /// Targeted single-column ImageUrl write. The cover-art sweep walks a
        /// snapshot taken at sweep start; re-saving whole entities from it would
        /// clobber concurrent edits (same rationale as SetLastSearchTimeAsync).
        /// </summary>
        Task SetImageUrlAsync(int audiobookId, string? imageUrl);

        /// <summary>
        /// How many audiobooks carry a verification verdict stamped at or after
        /// <paramref name="sinceUtc"/>. Every processed book gets
        /// <see cref="Audiobook.VerifiedAt"/> stamped regardless of outcome (and
        /// manual verdicts stamp it too), so this counts books actually checked —
        /// the dashboard's "done today" figure. Counting durable job rows instead
        /// made a still-running mega-job report zero until it finished.
        /// </summary>
        Task<int> CountVerifiedSinceAsync(DateTime sinceUtc, CancellationToken ct = default);

        /// <summary>
        /// Which of <paramref name="candidateIds"/> already carry a verification
        /// verdict stamped at or after <paramref name="sinceUtc"/>. Used to prune
        /// an explicit-id verification job's list on restart-rehydration: a book
        /// already (re-)verified since the job's original EnqueuedAt was handled
        /// by an earlier, interrupted run of that same job, so re-running it
        /// again would silently discard work and make the job's remaining size
        /// balloon back toward its full original count on every restart.
        /// </summary>
        Task<List<int>> GetIdsVerifiedSinceAsync(DateTime sinceUtc, IReadOnlyCollection<int> candidateIds, CancellationToken ct = default);

        /// <summary>
        /// Ids of agent-judged books whose stored verdict the deterministic
        /// matcher could not settle (flagged or unverifiable, with a transcript)
        /// and that carry no AI review yet — the backfill population for the AI
        /// verdict review. Ordered by id, cursor-paged via <paramref name="afterId"/>.
        /// </summary>
        Task<List<int>> GetAiReviewCandidateIdsAsync(int afterId, int limit, CancellationToken ct = default);

        /// <summary>
        /// Best-effort creation of the partial unique index on Audiobooks.Asin
        /// (cross-process duplicate backstop). Skips — without failing — when
        /// the provider is non-relational or duplicate ASINs already exist.
        /// </summary>
        Task<AsinIndexEnsureResult> EnsureAsinUniqueIndexAsync(CancellationToken ct = default);
        Task<bool> DeleteAsync(Audiobook audiobook);

        /// <summary>
        /// Books the automatic metadata backfill should look up next: they hold
        /// files, carry an ASIN or ISBN to look up by, have at least one core text
        /// field blank, and were not attempted since <paramref name="retryBeforeUtc"/>.
        /// Never-attempted books come first, then the longest-ago attempts.
        /// </summary>
        Task<List<Audiobook>> GetMetadataBackfillCandidatesAsync(
            int max,
            DateTime retryBeforeUtc,
            CancellationToken ct = default);

        /// <summary>
        /// Targeted single-column write of <see cref="Audiobook.MetadataBackfillAttemptedAt"/>
        /// so a lookup that found nothing is still recorded without re-saving the row.
        /// </summary>
        Task SetMetadataBackfillAttemptedAtAsync(int audiobookId, DateTime attemptedAtUtc, CancellationToken ct = default);
        Task<bool> RewritePathReferencesAsync(
            int audiobookId,
            string? sourceBasePath,
            string targetBasePath,
            FileSystemPathSemantics sourceSemantics,
            FileSystemPathSemantics targetSemantics,
            CancellationToken ct = default,
            FileSystemCaseSensitivityMode targetCaseSensitivityMode = FileSystemCaseSensitivityMode.Auto);
        Task<bool> RewriteMovedPathReferencesAsync(
            int audiobookId,
            string? sourceBasePath,
            string targetBasePath,
            FileSystemPathSemantics sourceSemantics,
            FileSystemPathSemantics targetSemantics,
            IReadOnlyDictionary<string, string> targetPhysicalObjectIdentities,
            DateTime targetPhysicalIdentityObservedAtUtc,
            CancellationToken ct = default,
            FileSystemCaseSensitivityMode targetCaseSensitivityMode = FileSystemCaseSensitivityMode.Auto);
        Task<bool> DeleteByIdAsync(int id);
        Task<bool> RewriteRelocatedPathReferencesAsync(
            int audiobookId,
            string sourcePath,
            string targetPath,
            MovePlacementCoordinates placement,
            FileSystemPathSemantics sourceSemantics,
            FileSystemPathSemantics targetSemantics,
            IReadOnlyDictionary<string, string> targetPhysicalObjectIdentities,
            DateTime targetPhysicalIdentityObservedAtUtc,
            CancellationToken ct = default,
            FileSystemCaseSensitivityMode targetCaseSensitivityMode = FileSystemCaseSensitivityMode.Auto);
        Task SaveChangesAsync(CancellationToken ct = default);
        Task<bool> UpdateWithIdentifierReplaceAsync(Audiobook audiobook, List<AudiobookExternalIdentifier> newIdentifiers, CancellationToken ct = default);
    }

    public enum AsinIndexOutcome
    {
        Ensured,
        SkippedDuplicatesExist,
        SkippedNonRelational,
    }

    /// <summary>Outcome of the startup unique-ASIN index ensure step.</summary>
    public sealed class AsinIndexEnsureResult
    {
        public AsinIndexOutcome Outcome { get; set; }
        public int DuplicateAsinGroups { get; set; }
    }

    /// <summary>Row counts from a duplicate-record merge.</summary>
    public sealed class AudiobookMergeCounts
    {
        public int DownloadsReassigned { get; set; }
        public int HistoryReassigned { get; set; }
        public int MoveJobsReassigned { get; set; }
        public int RowsDeleted { get; set; }
    }

}
