using EduHub.Application.Abstractions;

namespace EduHub.Application.Auth;

public record RefreshCommand(string RefreshToken);

/// <summary>Đổi refresh token lấy cặp token mới (xoay vòng) hoặc đăng xuất (thu hồi).</summary>
public class RefreshCommandHandler(
    IAccountRepository accounts,
    ITokenService tokens,
    IRefreshTokenStore store,
    TimeProvider clock)
{
    public async Task<LoginResult> HandleAsync(RefreshCommand command, CancellationToken ct = default)
    {
        // TODO 2.7: băm token nhận được (RefreshTokens.Hash) rồi tìm trong store; không thấy => UnauthorizedAccessException
        // TODO 2.8: token ĐÃ BỊ THU HỒI mà vẫn được dùng lại => nghi bị đánh cắp:
        //           store.RevokeAllAsync(userId, now) + SaveChangesAsync, rồi ném UnauthorizedAccessException
        // TODO 2.9: token hết hạn => UnauthorizedAccessException
        // TODO 2.10: tìm account theo stored.UserId; thu hồi token cũ (stored.Revoke(now));
        //            phát cặp mới bằng LoginCommandHandler.IssueAsync(...)
        var now = clock.GetUtcNow().UtcDateTime;
        var stored = await store.FindByHashAsync(RefreshTokens.Hash(command.RefreshToken), ct);   // 2.7
        if (stored is null)
            throw new UnauthorizedAccessException("Refresh token không hợp lệ.");

        if (stored.IsRevoked)                                                                      // 2.8: dùng lại token cũ
        {
            await store.RevokeAllAsync(stored.UserId, now, ct);
            await store.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException("Refresh token đã bị thu hồi.");
        }

        if (stored.IsExpired(now))                                                                 // 2.9
            throw new UnauthorizedAccessException("Refresh token đã hết hạn.");

        var account = await accounts.FindByIdAsync(stored.UserId, ct)                              // 2.10
            ?? throw new UnauthorizedAccessException("Tài khoản không còn tồn tại.");

        stored.Revoke(now);                                                                        // dùng một lần
        return await LoginCommandHandler.IssueAsync(account, tokens, store, clock, ct);
    }

    public async Task LogoutAsync(RefreshCommand command, CancellationToken ct = default)
    {
        // TODO 2.11: tìm token theo bản băm; có thì Revoke + SaveChanges; không có cũng KHÔNG báo lỗi
        var stored = await store.FindByHashAsync(RefreshTokens.Hash(command.RefreshToken), ct);    // 2.11
        if (stored is null) return;           // không có cũng KHÔNG báo lỗi
        stored.Revoke(clock.GetUtcNow().UtcDateTime);
        await store.SaveChangesAsync(ct);
    }
}
