using Backend.Models;
using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public record CreatePagamentoRequest(
    [Required] Guid AlunoId,
    [Required] Guid PlanoId,
    MetodoPagamento Metodo,
    decimal Valor,
    string? TransactionId
);

public record PagamentoResponse(
    Guid Id,
    Guid AlunoId,
    string AlunoNome,
    Guid PlanoId,
    string PlanoNome,
    DateTime DataPagamento,
    MetodoPagamento Metodo,
    decimal Valor,
    string? TransactionId
);
