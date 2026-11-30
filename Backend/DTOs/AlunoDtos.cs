using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public record CreateAlunoRequest(
    [Required][MaxLength(100)] string Nome,
    [Required][EmailAddress] string Email,
    DateTime DataNascimento,
    string? Telefone,
    Guid PlanoId
);

public record UpdateAlunoRequest(
    [Required][MaxLength(100)] string Nome,
    [Required][EmailAddress] string Email,
    DateTime DataNascimento,
    string? Telefone,
    Guid PlanoId
);

public record AlunoResponse(
    Guid Id,
    string Nome,
    string Email,
    DateTime DataNascimento,
    string? Telefone,
    Guid PlanoId,
    string? PlanoNome
);
