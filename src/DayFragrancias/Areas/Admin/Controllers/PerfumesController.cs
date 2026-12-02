using System.Globalization;
using DayFragrancias.Application.Dtos;
using DayFragrancias.Application.Interfaces;
using DayFragrancias.Areas.Admin.Models;
using DayFragrancias.Domain.Entities;
using DayFragrancias.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayFragrancias.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public class PerfumesController(IPerfumeService perfumeService) : Controller
{
    private const long MaxRequestSizeBytes = 2 * ImageFileValidator.MaxFileSizeBytes + 1024 * 1024;

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var perfumes = await perfumeService.GetAllAsync(cancellationToken);
        return View(perfumes);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new PerfumeFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSizeBytes)]
    public async Task<IActionResult> Create(PerfumeFormViewModel model, CancellationToken cancellationToken)
    {
        if (model.BottleImage is null)
        {
            ModelState.AddModelError(nameof(model.BottleImage), "Envie a foto do frasco.");
        }

        await ValidateImageAsync(model.BottleImage, nameof(model.BottleImage), cancellationToken);
        await ValidateImageAsync(model.BoxImage, nameof(model.BoxImage), cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var bottleStream = model.BottleImage!.OpenReadStream();
        await using var boxStream = model.BoxImage?.OpenReadStream();

        await perfumeService.CreateAsync(
            ToInput(model),
            ToUpload(model.BottleImage, bottleStream),
            model.BoxImage is not null ? ToUpload(model.BoxImage, boxStream!) : null,
            cancellationToken);

        TempData["AdminMessage"] = "Perfume cadastrado com sucesso.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var perfume = await perfumeService.GetByIdAsync(id, cancellationToken);
        if (perfume is null)
        {
            return NotFound();
        }

        return View(ToFormViewModel(perfume));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSizeBytes)]
    public async Task<IActionResult> Edit(int id, PerfumeFormViewModel model, CancellationToken cancellationToken)
    {
        await ValidateImageAsync(model.BottleImage, nameof(model.BottleImage), cancellationToken);
        await ValidateImageAsync(model.BoxImage, nameof(model.BoxImage), cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(await WithCurrentImagesAsync(id, model, cancellationToken));
        }

        await using var bottleStream = model.BottleImage?.OpenReadStream();
        await using var boxStream = model.BoxImage?.OpenReadStream();

        var updated = await perfumeService.UpdateAsync(
            id,
            ToInput(model),
            model.BottleImage is not null ? ToUpload(model.BottleImage, bottleStream!) : null,
            model.BoxImage is not null ? ToUpload(model.BoxImage, boxStream!) : null,
            model.RemoveBoxImage,
            cancellationToken);

        if (!updated)
        {
            return NotFound();
        }

        TempData["AdminMessage"] = "Perfume atualizado com sucesso.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var perfume = await perfumeService.GetByIdAsync(id, cancellationToken);
        if (perfume is null)
        {
            return NotFound();
        }

        return View(perfume);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var deleted = await perfumeService.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound();
        }

        TempData["AdminMessage"] = "Perfume excluído.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateImageAsync(IFormFile? file, string fieldName, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return;
        }

        await using var stream = file.OpenReadStream();
        var error = await ImageFileValidator.ValidateAsync(ToUpload(file, stream), cancellationToken);
        if (error is not null)
        {
            ModelState.AddModelError(fieldName, error);
        }
    }

    private async Task<PerfumeFormViewModel> WithCurrentImagesAsync(int id, PerfumeFormViewModel model, CancellationToken cancellationToken)
    {
        var perfume = await perfumeService.GetByIdAsync(id, cancellationToken);
        model.Id = id;
        model.CurrentBottleImagePath = perfume?.BottleImagePath;
        model.CurrentBoxImagePath = perfume?.BoxImagePath;
        return model;
    }

    private static ImageUpload ToUpload(IFormFile file, Stream stream) =>
        new(stream, file.FileName, file.Length);

    private static PerfumeInput ToInput(PerfumeFormViewModel model) =>
        new(
            model.Name,
            model.Gender!.Value,
            model.OlfactoryFamily,
            model.Description,
            decimal.Parse(model.Price.Replace(',', '.'), CultureInfo.InvariantCulture),
            model.Concentration,
            model.Longevity,
            model.Projection,
            model.Seasons,
            model.TimesOfDay,
            PerfumeFormViewModel.SplitList(model.TopNotes),
            PerfumeFormViewModel.SplitList(model.HeartNotes),
            PerfumeFormViewModel.SplitList(model.BaseNotes),
            PerfumeFormViewModel.SplitList(model.Occasions));

    private static PerfumeFormViewModel ToFormViewModel(Perfume perfume) =>
        new()
        {
            Id = perfume.Id,
            Name = perfume.Name,
            Gender = perfume.Gender,
            OlfactoryFamily = perfume.OlfactoryFamily,
            Description = perfume.Description,
            Price = perfume.Price.ToString("0.00", CultureInfo.GetCultureInfo("pt-BR")),
            Concentration = perfume.Concentration,
            Longevity = perfume.Longevity,
            Projection = perfume.Projection,
            Seasons = [.. PerfumeFormViewModel.SplitList(perfume.Seasons)],
            TimesOfDay = [.. PerfumeFormViewModel.SplitList(perfume.TimesOfDay)],
            TopNotes = JoinNotes(perfume, NoteLayer.Top),
            HeartNotes = JoinNotes(perfume, NoteLayer.Heart),
            BaseNotes = JoinNotes(perfume, NoteLayer.Base),
            Occasions = PerfumeFormViewModel.JoinList(perfume.Occasions.Select(link => link.Occasion.Name)),
            CurrentBottleImagePath = perfume.BottleImagePath,
            CurrentBoxImagePath = perfume.BoxImagePath
        };

    private static string JoinNotes(Perfume perfume, NoteLayer layer) =>
        PerfumeFormViewModel.JoinList(perfume.Notes.Where(link => link.Layer == layer).Select(link => link.Note.Name));
}
