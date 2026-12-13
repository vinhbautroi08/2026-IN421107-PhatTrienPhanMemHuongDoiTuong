using EduHub.Application.CheckIns;
using Microsoft.Extensions.Configuration;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EduHub.Infrastructure.Auth;

/// <summary>
/// Payload QR = base64url(json{eventId, issuedAt}) + "." + base64url(HMAC-SHA256).
/// Sống 15 phút. Ký bằng QrSettings:Secret (nếu không có thì dùng JwtSettings:Secret).
/// </summary>
public class QrTokenService(IConfiguration config, TimeProvider clock) : IQrTokenService
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private record Body(Guid EventId, long IssuedAt);

    public QrPayload Generate(Guid eventId)
    {
        // TODO 4.1: issued = clock.GetUtcNow(); tạo JSON { eventId, issuedAt (giây Unix) }
        // TODO 4.2: body = base64url(JSON); chữ ký = HMACSHA256(secret, body); payload = body + "." + chữ ký
        // TODO 4.3: trả QrPayload(payload, issued + Lifetime)
        var issued = clock.GetUtcNow();                                                       // 4.1
        var json = JsonSerializer.SerializeToUtf8Bytes(new Body(eventId, issued.ToUnixTimeSeconds()));
        var body = Base64Url.EncodeToString(json);                                            // 4.2
        var payload = $"{body}.{Base64Url.EncodeToString(Sign(body))}";
        return new QrPayload(payload, issued.UtcDateTime.Add(Lifetime));  
    }

    public QrValidation Validate(string payload, out Guid eventId)
    {
        eventId = Guid.Empty;
        // TODO 4.4: tách payload thành 2 phần; sai định dạng => QrValidation.Invalid
        // TODO 4.5: kiểm tra CHỮ KÝ trước (CryptographicOperations.FixedTimeEquals); sai => Invalid
        // TODO 4.6: đọc eventId + issuedAt; quá 15 phút => QrValidation.Expired; còn hạn => Valid
        // Gợi ý: bắt FormatException / JsonException và trả Invalid (payload rác không được làm sập API)
        eventId = Guid.Empty;
        try
        {
            var parts = payload.Split('.');                                                   // 4.4
            if (parts.Length != 2) return QrValidation.Invalid;

            var signature = Base64Url.DecodeFromChars(parts[1]);                              // 4.5: CHỮ KÝ trước
            if (!CryptographicOperations.FixedTimeEquals(Sign(parts[0]), signature))
                return QrValidation.Invalid;

            var body = JsonSerializer.Deserialize<Body>(Base64Url.DecodeFromChars(parts[0])); // 4.6
            if (body is null) return QrValidation.Invalid;

            eventId = body.EventId;
            var expiresAt = DateTimeOffset.FromUnixTimeSeconds(body.IssuedAt).Add(Lifetime);
            return clock.GetUtcNow() > expiresAt ? QrValidation.Expired : QrValidation.Valid;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            return QrValidation.Invalid;          // chuỗi rác không được làm sập API
        }
    }
    private byte[] Sign(string data)
    {
        var secret = config["QrSettings:Secret"] ?? config["JwtSettings:Secret"]
            ?? throw new InvalidOperationException("Thiếu secret để ký QR.");
        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data));
    }
}
