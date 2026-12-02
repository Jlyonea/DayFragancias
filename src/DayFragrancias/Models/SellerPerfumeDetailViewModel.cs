namespace DayFragrancias.Models;

/// <summary>Seller product detail: the perfume plus the similar alternatives to offer.</summary>
public record SellerPerfumeDetailViewModel(PerfumeViewModel Perfume, IReadOnlyList<PerfumeViewModel> SimilarPerfumes);
