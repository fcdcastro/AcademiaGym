using System;
using System.ComponentModel.DataAnnotations;

namespace Backend.Models
{
    public class Aluno
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [MaxLength(100)]
        public string Nome { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        public DateTime DataNascimento { get; set; }

        public string? Telefone { get; set; }

        // Navigation
        public Guid PlanoId { get; set; }
        public Plano? Plano { get; set; }
    }
}
