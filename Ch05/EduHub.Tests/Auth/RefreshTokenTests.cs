using EduHub.Application.Auth;
using EduHub.Tests.Support;
using Xunit;
using EduHub.Application.Abstractions;
using Moq;

namespace EduHub.Tests.Auth;

public class RefreshTokenTests
{
    
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero));
    private readonly InMemoryRefreshTokenStore _store = new();
    private readonly Account _account = TestAccounts.Member();
    private readonly RefreshCommandHandler _refresh;
    private readonly LoginCommandHandler _login;

    public RefreshTokenTests()
    {
        var repo = new Mock<IAccountRepository>();
        repo.Setup(r => r.FindByEmailAsync(_account.Email, It.IsAny<CancellationToken>())).ReturnsAsync(_account);
        repo.Setup(r => r.FindByIdAsync(_account.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_account);

        var hasher = new Mock<IPasswordHasher>();
        hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(true);

        var tokens = new Mock<ITokenService>();
        tokens.Setup(t => t.ExpiresInSeconds).Returns(3600);
        tokens.Setup(t => t.RefreshTokenDays).Returns(7);
        tokens.Setup(t => t.GenerateAccessToken(It.IsAny<Account>())).Returns(() => "jwt-" + Guid.NewGuid());

        _login = new LoginCommandHandler(repo.Object, hasher.Object, tokens.Object, _store, _clock);
        _refresh = new RefreshCommandHandler(repo.Object, tokens.Object, _store, _clock);
    }

    private async Task<string> LoginAsync() =>
    (await _login.HandleAsync(new LoginCommand(_account.Email, "pw"))).RefreshToken;

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsNewPairAndRevokesOld()
    {
        // TODO 6.4: đăng nhập lấy refresh token A; gọi RefreshCommandHandler với A
        //           => nhận refresh token B khác A, và token A trong store đã IsRevoked
        var first = await LoginAsync();
        var second = await _refresh.HandleAsync(new RefreshCommand(first));

        Assert.NotEqual(first, second.RefreshToken);
        Assert.True(_store.Tokens.Single(t => t.TokenHash == RefreshTokens.Hash(first)).IsRevoked);
    }
    

    [Fact]
    public async Task Refresh_ReusingOldToken_RevokesWholeSession()
    {
        // TODO 6.5: sau khi đổi A lấy B, dùng lại A => UnauthorizedAccessException,
        //           và B cũng bị từ chối (cả phiên bị thu hồi)
        var first = await LoginAsync();
        var second = await _refresh.HandleAsync(new RefreshCommand(first));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _refresh.HandleAsync(new RefreshCommand(first)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _refresh.HandleAsync(new RefreshCommand(second.RefreshToken)));
    }

    [Fact]
    public async Task Refresh_AfterExpiry_IsRejected()
    {
        // TODO 6.6: ManualClock.Advance(TimeSpan.FromDays(8)) rồi refresh => UnauthorizedAccessException
        var token = await LoginAsync();
        _clock.Advance(TimeSpan.FromDays(8));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _refresh.HandleAsync(new RefreshCommand(token)));
    }
}
