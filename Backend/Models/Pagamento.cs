using System;
using System.ComponentModel.DataAnnotations;

namespace Backend.Models
{
    public enum MetodoPagamento
    {
        Pix,
        Boleto,
        Cartao
    }

    public class Pagamento
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid AlunoId { get; set; }
        public Aluno? Aluno { get; set; }

        public Guid PlanoId { get; set; }
        public Plano? Plano { get; set; }

        public DateTime DataPagamento { get; set; } = DateTime.UtcNow;

        public MetodoPagamento Metodo { get; set; }

        public decimal Valor { get; set; }

        public string? TransactionId { get; set; }
    }
}
