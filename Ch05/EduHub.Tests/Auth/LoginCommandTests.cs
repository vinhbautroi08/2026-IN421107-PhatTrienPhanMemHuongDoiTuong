using EduHub.Application.Abstractions;
using EduHub.Application.Auth;
using EduHub.Infrastructure.Auth;
using EduHub.Tests.Support;
using Moq;
using Xunit;
using EduHub.Domain.Entities;

namespace EduHub.Tests.Auth;

public class LoginCommandTests
{
    private static readonly ManualClock Clock = new(new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero));

    private static (LoginCommandHandler handler, InMemoryRefreshTokenStore store) Build(bool passwordOk)
    {
        var account = TestAccounts.Member();

        var repo = new Mock<IAccountRepository>();
        repo.Setup(r => r.FindByEmailAsync("an@eduhub.local", It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);

        var hasher = new Mock<IPasswordHasher>();
        hasher.Setup(h => h.Verify(It.IsAny<string>(), "salt:hash")).Returns(passwordOk);

        var tokens = new Mock<ITokenService>();
        tokens.Setup(t => t.ExpiresInSeconds).Returns(3600);
        tokens.Setup(t => t.RefreshTokenDays).Returns(7);
        tokens.Setup(t => t.GenerateAccessToken(account)).Returns("jwt-token");

        var store = new InMemoryRefreshTokenStore();
        return (new LoginCommandHandler(repo.Object, hasher.Object, tokens.Object, store, Clock), store);
    }


    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsToken()
    {
        // TODO 6.1: Arrange: mock IAccountRepository (trả TestAccounts.Member()), IPasswordHasher.Verify = true,
        //           ITokenService (ExpiresInSeconds = 3600, RefreshTokenDays = 7, GenerateAccessToken trả "jwt-token"),
        //           InMemoryRefreshTokenStore, ManualClock
        // Act: gọi LoginCommandHandler.HandleAsync
        // Assert: AccessToken và RefreshToken không rỗng
        var (handler, _) = Build(passwordOk: true);
        var result = await handler.HandleAsync(new LoginCommand("an@eduhub.local", "pw"));

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.Equal(3600, result.ExpiresIn);
        
    }

    [Fact]
    public async Task Login_WithWrongPassword_ThrowsUnauthorized()
    {
        // TODO 6.2: IPasswordHasher.Verify trả false => Assert.ThrowsAsync<UnauthorizedAccessException>
        //           và store không được chứa refresh token nào
        var (handler, store) = Build(passwordOk: false);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new LoginCommand("an@eduhub.local", "wrong")));
        Assert.Empty(store.Tokens);
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        // TODO 6.3 (test MỚI, tự viết): dùng Argon2PasswordHasher thật:
        //   - Verify đúng mật khẩu => true; sai mật khẩu => false
        //   - Hash cùng một mật khẩu hai lần => hai chuỗi khác nhau (salt ngẫu nhiên)
        var hasher = new Argon2PasswordHasher();
        var hash = hasher.Hash("password123");

        Assert.True(hasher.Verify("password123", hash));
        Assert.False(hasher.Verify("wrong", hash));
        Assert.NotEqual(hash, hasher.Hash("password123"));
    }
}
