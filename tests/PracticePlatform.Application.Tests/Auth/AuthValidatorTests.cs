using Microsoft.Extensions.Options;
using PracticePlatform.Application.Auth;

namespace PracticePlatform.Application.Tests.Auth;

public class AuthValidatorTests
{
    [Fact]
    public void LoginRequest_RequiresEmailAndPassword()
    {
        var validator = new LoginRequestValidator();

        Assert.False(validator.Validate(new LoginRequest("code", string.Empty, "pw")).IsValid);
        Assert.False(validator.Validate(new LoginRequest("code", "a@b.c", string.Empty)).IsValid);
        Assert.True(validator.Validate(new LoginRequest("code", "a@b.c", "some-password")).IsValid);
        // Tenant code is optional: platform operators log in without one.
        Assert.True(validator.Validate(new LoginRequest(null, "a@b.c", "some-password")).IsValid);
    }

    [Fact]
    public void LoginRequest_CapsPasswordLength_ToPreventHashingAbuse()
    {
        var validator = new LoginRequestValidator();

        Assert.False(validator.Validate(new LoginRequest(null, "a@b.c", new string('x', 129))).IsValid);
    }

    [Fact]
    public void ChangePassword_EnforcesConfiguredMinimumLength()
    {
        var validator = new ChangePasswordRequestValidator(Options.Create(new AuthOptions()));

        Assert.False(validator.Validate(new ChangePasswordRequest("current", "elevenchars")).IsValid);
        Assert.True(validator.Validate(new ChangePasswordRequest("current", "twelve-chars")).IsValid);
    }
}
