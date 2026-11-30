using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public record CreatePlanoRequest(
    [Required][MaxLength(100)] string Nome,
    decimal ValorMensal,
    string? Descricao
);

public record UpdatePlanoRequest(
    [Required][MaxLength(100)] string Nome,
    decimal ValorMensal,
    string? Descricao
);

public record PlanoResponse(
    Guid Id,
    string Nome,
    decimal ValorMensal,
    string? Descricao,
    int TotalAlunos
);
