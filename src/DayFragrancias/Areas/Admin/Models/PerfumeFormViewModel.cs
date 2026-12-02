using System.ComponentModel.DataAnnotations;
using DayFragrancias.Domain.Entities;

namespace DayFragrancias.Areas.Admin.Models;

public class PerfumeFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Informe o nome.")]
    [StringLength(120, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Nome")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Selecione o público.")]
    [Display(Name = "Público")]
    public PerfumeGender? Gender { get; set; }

    [Required(ErrorMessage = "Informe a família olfativa.")]
    [StringLength(100, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Família olfativa")]
    public string OlfactoryFamily { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a descrição.")]
    [StringLength(1000, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Descrição")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe o preço.")]
    [RegularExpression(@"^\d{1,6}([.,]\d{1,2})?$", ErrorMessage = "Preço inválido. Exemplo: 289,90")]
    [Display(Name = "Preço (R$)")]
    public string Price { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a concentração.")]
    [StringLength(60, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Concentração")]
    public string Concentration { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a fixação.")]
    [StringLength(60, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Fixação")]
    public string Longevity { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a projeção.")]
    [StringLength(40, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Projeção")]
    public string Projection { get; set; } = string.Empty;

    [Display(Name = "Melhor época")]
    public List<string> Seasons { get; set; } = [];

    [Display(Name = "Melhor momento")]
    public List<string> TimesOfDay { get; set; } = [];

    public static IReadOnlyList<string> ProjectionOptions { get; } = ["Suave", "Moderada", "Forte", "Muito forte"];

    [StringLength(500, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Notas de saída")]
    public string? TopNotes { get; set; }

    [StringLength(500, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Notas de corpo")]
    public string? HeartNotes { get; set; }

    [StringLength(500, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Notas de fundo")]
    public string? BaseNotes { get; set; }

    [StringLength(500, ErrorMessage = "Máximo de {1} caracteres.")]
    [Display(Name = "Ocasiões recomendadas")]
    public string? Occasions { get; set; }

    [Display(Name = "Foto do frasco")]
    public IFormFile? BottleImage { get; set; }

    [Display(Name = "Foto da caixa")]
    public IFormFile? BoxImage { get; set; }

    [Display(Name = "Remover foto da caixa")]
    public bool RemoveBoxImage { get; set; }

    public string? CurrentBottleImagePath { get; set; }

    public string? CurrentBoxImagePath { get; set; }

    public static IReadOnlyList<string> SplitList(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string JoinList(IEnumerable<string> values) =>
        string.Join(", ", values);
}
