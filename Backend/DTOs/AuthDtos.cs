using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public record RegisterRequest(
    [Required][MaxLength(100)] string Nome,
    [Required][EmailAddress] string Email,
    [Required][MinLength(6)] string Senha
);

public record LoginRequest(
    [Required][EmailAddress] string Email,
    [Required] string Senha
);

public record AuthResponse(
    string Token,
    string Nome,
    string Email
);
