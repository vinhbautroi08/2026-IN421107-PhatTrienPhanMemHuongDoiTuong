using EduHub.Application.CheckIns;
using EduHub.Infrastructure.Auth;
using EduHub.Tests.Support;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EduHub.Tests.CheckIns;

public class QrTokenServiceTests
{
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero));

    // Gợi ý tạo service: new QrTokenService(config, _clock) với config từ
    // new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["QrSettings:Secret"] = "..." }).Build()
    private QrTokenService Build(string secret = "bi-mat-dung-de-ky-qr-it-nhat-32-ky-tu-1234") =>
    new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["QrSettings:Secret"] = secret })
        .Build(), _clock);


    [Fact]
    public void Validate_FreshToken_IsValidAndReturnsEventId()
    {
        // TODO 6.7: Generate(eventId) rồi Validate => QrValidation.Valid và eventId khớp
        var qr = Build();
        var eventId = Guid.NewGuid();
        var payload = qr.Generate(eventId);

        Assert.Equal(QrValidation.Valid, qr.Validate(payload.Payload, out var got));
        Assert.Equal(eventId, got);
    }

    [Fact]
    public void Validate_After15Minutes_IsExpired()
    {
        // TODO 6.8: _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1)) => QrValidation.Expired
        var qr = Build();
        var payload = qr.Generate(Guid.NewGuid());
        _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        Assert.Equal(QrValidation.Expired, qr.Validate(payload.Payload, out _));
    }

    [Fact]
    public void Validate_TamperedBody_IsInvalid()
    {
        // TODO 6.9: ghép phần nội dung của QR này với chữ ký của QR khác => QrValidation.Invalid
        var qr = Build();
        var real = qr.Generate(Guid.NewGuid()).Payload;
        var forged = qr.Generate(Guid.NewGuid()).Payload;
        var tampered = forged.Split('.')[0] + "." + real.Split('.')[1];         // nội dung này + chữ ký kia

        Assert.Equal(QrValidation.Invalid, qr.Validate(tampered, out _));
    }
}
