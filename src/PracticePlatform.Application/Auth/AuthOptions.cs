using System.ComponentModel.DataAnnotations;

namespace PracticePlatform.Application.Auth;

/// <summary>
/// Authentication policy (DD-001 §6). Bound from the "Auth" configuration
/// section and validated at startup — a misconfigured policy fails the boot,
/// it does not silently weaken security. Defaults align to ASVS L2 / NIST
/// 800-63B: length over composition rules, PBKDF2-HMAC-SHA512 at OWASP-current
/// iterations.
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    [Range(12, 128)]
    public int PasswordMinLength { get; set; } = 12;

    [Range(1, 20)]
    public int MaxFailedLoginAttempts { get; set; } = 5;

    [Range(1, 1440)]
    public int LockoutMinutes { get; set; } = 15;

    [Range(1, 480)]
    public int SessionIdleTimeoutMinutes { get; set; } = 30;

    [Range(1, 72)]
    public int SessionAbsoluteHours { get; set; } = 10;

    [Range(1, 60)]
    public int AccessTokenMinutes { get; set; } = 10;

    /// <summary>PBKDF2-HMAC-SHA512 iterations (Identity v3 format). OWASP guidance for SHA512 is 210k.</summary>
    [Range(100_000, 2_000_000)]
    public int PasswordHashIterations { get; set; } = 210_000;
}
