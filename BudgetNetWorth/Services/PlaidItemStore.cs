using System.Text.Json;
using System.Text.Json.Serialization;
using BudgetNetWorth.Models;
using Microsoft.AspNetCore.DataProtection;

namespace BudgetNetWorth.Services;

public sealed class PlaidItemStore
{
    private readonly string _dataPath;
    private readonly IDataProtector _protector;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public PlaidItemStore(IWebHostEnvironment environment, IDataProtectionProvider protectionProvider)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        _dataPath = Path.Combine(dataDirectory, "plaid-items.json");
        _protector = protectionProvider.CreateProtector("BudgetNetWorth.PlaidAccessTokens.v1");
    }

    public async Task<IReadOnlyList<PlaidItemRecord>> GetAllAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return (await LoadCoreAsync()).Select(CloneWithoutToken).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PlaidItemRecord?> GetAsync(string itemId)
    {
        await _gate.WaitAsync();
        try
        {
            var item = (await LoadCoreAsync()).FirstOrDefault(value => value.ItemId == itemId);
            if (item is null)
            {
                return null;
            }

            var copy = CloneWithoutToken(item);
            copy.AccessToken = _protector.Unprotect(item.ProtectedAccessToken);
            return copy;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertAsync(PlaidItemRecord item)
    {
        await _gate.WaitAsync();
        try
        {
            var items = await LoadCoreAsync();
            var existing = items.FirstOrDefault(value => value.ItemId == item.ItemId);
            var protectedToken = string.IsNullOrWhiteSpace(item.AccessToken)
                ? existing?.ProtectedAccessToken ?? string.Empty
                : _protector.Protect(item.AccessToken);

            if (existing is null)
            {
                existing = new PlaidItemRecord();
                items.Add(existing);
            }

            existing.ItemId = item.ItemId;
            existing.InstitutionId = item.InstitutionId;
            existing.InstitutionName = item.InstitutionName;
            existing.ConnectionType = PlaidConnectionTypes.Normalize(item.ConnectionType);
            existing.ProtectedAccessToken = protectedToken;
            existing.Cursor = item.Cursor;
            existing.ConnectedAt = item.ConnectedAt;
            existing.LastSyncedAt = item.LastSyncedAt;
            existing.LastError = item.LastError;
            await SaveCoreAsync(items);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateSyncAsync(string itemId, string cursor, DateTime syncedAt)
    {
        await UpdateAsync(itemId, item =>
        {
            item.Cursor = cursor;
            item.LastSyncedAt = syncedAt;
            item.LastError = string.Empty;
        });
    }

    public Task UpdateErrorAsync(string itemId, string message) =>
        UpdateAsync(itemId, item => item.LastError = message);

    public async Task<bool> RemoveAsync(string itemId)
    {
        await _gate.WaitAsync();
        try
        {
            var items = await LoadCoreAsync();
            var removed = items.RemoveAll(item => item.ItemId == itemId) > 0;
            if (removed)
            {
                await SaveCoreAsync(items);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task UpdateAsync(string itemId, Action<PlaidItemRecord> update)
    {
        await _gate.WaitAsync();
        try
        {
            var items = await LoadCoreAsync();
            var item = items.FirstOrDefault(value => value.ItemId == itemId)
                ?? throw new InvalidOperationException("Plaid connection was not found.");
            update(item);
            await SaveCoreAsync(items);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<PlaidItemRecord>> LoadCoreAsync()
    {
        if (!File.Exists(_dataPath))
        {
            return [];
        }

        await using var stream = File.OpenRead(_dataPath);
        return await JsonSerializer.DeserializeAsync<List<PlaidItemRecord>>(stream, _jsonOptions) ?? [];
    }

    private async Task SaveCoreAsync(IReadOnlyList<PlaidItemRecord> items)
    {
        await using var stream = File.Create(_dataPath);
        await JsonSerializer.SerializeAsync(stream, items, _jsonOptions);
    }

    private static PlaidItemRecord CloneWithoutToken(PlaidItemRecord item) => new()
    {
        ItemId = item.ItemId,
        InstitutionId = item.InstitutionId,
        InstitutionName = item.InstitutionName,
        ConnectionType = PlaidConnectionTypes.Normalize(item.ConnectionType),
        Cursor = item.Cursor,
        ConnectedAt = item.ConnectedAt,
        LastSyncedAt = item.LastSyncedAt,
        LastError = item.LastError
    };
}

public sealed class PlaidItemRecord
{
    public string ItemId { get; set; } = string.Empty;
    public string InstitutionId { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string ConnectionType { get; set; } = PlaidConnectionTypes.Banking;
    public string ProtectedAccessToken { get; set; } = string.Empty;
    [JsonIgnore]
    public string AccessToken { get; set; } = string.Empty;
    public string Cursor { get; set; } = string.Empty;
    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSyncedAt { get; set; }
    public string LastError { get; set; } = string.Empty;
}
