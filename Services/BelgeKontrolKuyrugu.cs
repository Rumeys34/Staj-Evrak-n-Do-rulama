using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;

namespace StajEvrakDogrulama.Services;

public sealed class BelgeKontrolKuyrugu : BackgroundService
{
    private readonly Channel<int> _kuyruk = Channel.CreateUnbounded<int>();
    private readonly ConcurrentDictionary<int, byte> _bekleyen = new();
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BelgeKontrolKuyrugu> _logger;

    public BelgeKontrolKuyrugu(IServiceScopeFactory scopeFactory, ILogger<BelgeKontrolKuyrugu> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public void Ekle(int id)
    {
        if (_bekleyen.TryAdd(id, 0))
            _kuyruk.Writer.TryWrite(id);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VeritabaniBaglami>();
            var ids = await db.Ek16Belgeler
                .Where(b => b.Durum == Ek16Belge.DurumKontrolBekliyor)
                .Select(b => b.Id).ToListAsync(stoppingToken);
            foreach (var id in ids) Ekle(id);
        }

        await foreach (var id in _kuyruk.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<Ek16KontrolService>();
                await service.KontrolEt(id);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Belge {BelgeId} kontrol edilemedi.", id);
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<VeritabaniBaglami>();
                var belge = await db.Ek16Belgeler.FindAsync(id);
                if (belge != null)
                {
                    belge.Durum = Ek16Belge.DurumHataliEksik;
                    belge.KontrolRaporu = "Belge işlenemedi. Lütfen dosyayı kontrol edip yeniden yükleyin.";
                    await db.SaveChangesAsync(stoppingToken);
                }
            }
            finally
            {
                _bekleyen.TryRemove(id, out _);
            }
        }
    }
}
