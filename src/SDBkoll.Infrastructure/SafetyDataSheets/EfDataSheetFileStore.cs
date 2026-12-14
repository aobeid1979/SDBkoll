using Microsoft.EntityFrameworkCore;

using SDBkoll.Application.SafetyDataSheets;
using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.SafetyDataSheets;

/// <summary>
/// Stores data sheet PDF files in PostgreSQL (table <c>safety_data_sheet_files</c>).
/// </summary>
/// <remarks>Uses one short-lived context per method, like the repositories.</remarks>
/// <param name="contextFactory">Creates database contexts.</param>
/// <param name="timeProvider">Gives the time a file is stored.</param>
public sealed class EfDataSheetFileStore(IDbContextFactory<SDBkollDbContext> contextFactory, TimeProvider timeProvider) : IDataSheetFileStore
{
    /// <inheritdoc />
    public async Task SaveAsync(Guid sheetId, byte[] content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Only for a data sheet the current company can see (decision 0009).
        if (!await context.SafetyDataSheets.AnyAsync(sheet => sheet.Id == sheetId, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The data sheet does not exist, or belongs to another company.");
        }

        var file = await context.DataSheetFiles.FindAsync([sheetId], cancellationToken).ConfigureAwait(false);
        if (file is null)
        {
            file = new StoredDataSheetFile { SheetId = sheetId };
            context.DataSheetFiles.Add(file);
        }

        file.Content = content;
        file.SizeBytes = content.Length;
        file.StoredAt = timeProvider.GetUtcNow();
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<byte[]?> GetAsync(Guid sheetId, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await context.DataSheetFiles.AsNoTracking()
            .Where(file => file.SheetId == sheetId)
            .Select(file => file.Content)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> WhichHaveFilesAsync(IReadOnlyCollection<Guid> sheetIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sheetIds);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Only the ids are read, never the file contents.
        var ids = await context.DataSheetFiles.AsNoTracking()
            .Where(file => sheetIds.Contains(file.SheetId))
            .Select(file => file.SheetId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ids.ToHashSet();
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid sheetId, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await context.DataSheetFiles
            .Where(file => file.SheetId == sheetId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
