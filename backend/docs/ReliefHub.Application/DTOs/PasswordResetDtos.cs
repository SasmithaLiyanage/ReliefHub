using System.ComponentModel.DataAnnotations;

namespace ReliefHub.Application.DTOs;

public class ForgotPasswordRequest
{
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = "";
}

public class ValidateResetTokenRequest
{
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = "";
    [Required, MaxLength(200)] public string Token { get; set; } = "";
}

public class ResetPasswordRequest
{
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = "";
    [Required, MaxLength(200)] public string Token { get; set; } = "";

    /// <summary>Same rules as registration (RegisterRequest.Password).</summary>
    [Required, MinLength(8), MaxLength(100)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$",
        ErrorMessage = "Password must contain upper-case, lower-case and a digit.")]
    public string NewPassword { get; set; } = "";
}

/// <summary>Always the same message, whether or not the email belongs to an account.</summary>
public record ForgotPasswordResponse(string Message);

public record ValidateResetTokenResponse(bool Valid);

public record ResetPasswordResponse(string Message);
