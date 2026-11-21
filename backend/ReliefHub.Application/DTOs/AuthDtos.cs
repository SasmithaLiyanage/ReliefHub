using System.ComponentModel.DataAnnotations;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs;

public class RegisterRequest
{
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = "";
    [Required, MaxLength(120)] public string FullName { get; set; } = "";
    [Required, MinLength(8), MaxLength(100)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$",
        ErrorMessage = "Password must contain upper-case, lower-case and a digit.")]
    public string Password { get; set; } = "";
}

public class LoginRequest
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public class RefreshRequest { [Required] public string RefreshToken { get; set; } = ""; }

public class CreateUserRequest : RegisterRequest
{
    [Required] public UserRole Role { get; set; }
    public Guid? OrganisationId { get; set; }
}

public class ChangeRoleRequest { [Required] public UserRole Role { get; set; } }
public class SetActiveRequest { public bool IsActive { get; set; } }

public record UserDto(Guid Id, string Email, string FullName, string Role, bool IsActive)
{
    public static UserDto From(User u) => new(u.Id, u.Email, u.FullName, u.Role.ToString(), u.IsActive);
}

public record AuthResponse(string AccessToken, string RefreshToken, DateTime ExpiresAtUtc, UserDto User);
