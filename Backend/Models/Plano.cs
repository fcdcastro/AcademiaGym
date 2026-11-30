using System;
using System.ComponentModel.DataAnnotations;

namespace Backend.Models
{
    public class Plano
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [MaxLength(100)]
        public string Nome { get; set; } = string.Empty;

        public decimal ValorMensal { get; set; }

        public string? Descricao { get; set; }

        // Navigation
        public ICollection<Aluno> Alunos { get; set; } = new List<Aluno>();
    }
}
