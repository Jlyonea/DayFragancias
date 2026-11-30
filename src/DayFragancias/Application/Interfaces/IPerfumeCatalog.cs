using DayFragancias.Domain.Entities;
using DayFragancias.Models;

namespace DayFragancias.Application.Interfaces;

/// <summary>Read-only storefront catalog loaded from the products data file.</summary>
public interface IPerfumeCatalog
{
    IReadOnlyList<PerfumeViewModel> GetAll();

    IReadOnlyList<PerfumeViewModel> GetByGender(PerfumeGender gender);

    IReadOnlyList<PerfumeViewModel> GetSimilar(PerfumeViewModel perfume, int count);
}
