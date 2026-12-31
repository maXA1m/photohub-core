using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;
using PhotoHub.Application.Users;
using PhotoHub.Web.Authorization;
using PhotoHub.Web.ViewModels.Photos;

namespace PhotoHub.Web.Controllers;

public sealed class PhotosController : Controller
{
    private const long MaxPhotoUploadBytes = 10 * 1024 * 1024;

    private readonly IPhotoService _photoService;
    private readonly IUserService _userService;
    private readonly IAuthorizationService _authorizationService;

    public PhotosController(
        IPhotoService photoService,
        IUserService userService,
        IAuthorizationService authorizationService)
    {
        _photoService = photoService;
        _userService = userService;
        _authorizationService = authorizationService;
    }

    [HttpGet("photos")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet("photos/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var result = await _photoService.GetByIdAsync(id, incrementViews: true, ct);
        if (result.IsFailure)
        {
            return NotFound();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            ViewData["CurrentUser"] = await _userService.GetCurrentUserAsync(ct);
        }

        return View(result.Value);
    }

    [Authorize]
    [HttpGet("photos/create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await PopulateCreateViewDataAsync(ct);
        return View(new CreatePhotoViewModel());
    }

    [Authorize]
    [HttpPost("photos/create")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxPhotoUploadBytes)]
    public async Task<IActionResult> Create(CreatePhotoViewModel viewModel, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            ModelState.AddModelError("file", "Please select an image file to upload.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateCreateViewDataAsync(ct);
            return View(viewModel);
        }

        var request = new CreatePhotoRequest(
            viewModel.Filter,
            viewModel.Description,
            viewModel.Tags,
            viewModel.Manufacturer,
            viewModel.Model,
            viewModel.Iso,
            viewModel.Exposure,
            viewModel.Aperture,
            viewModel.FocalLength);

        await using var stream = file!.OpenReadStream();
        var result = await _photoService.CreateAsync(request, stream, file.FileName, file.Length, ct);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            await PopulateCreateViewDataAsync(ct);
            return View(viewModel);
        }

        return RedirectToAction(nameof(Details), new { id = result.Value.Id });
    }

    [Authorize]
    [HttpGet("photos/edit/{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var result = await _photoService.GetByIdAsync(id, incrementViews: false, ct);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var authorizationResult = await _authorizationService.AuthorizeAsync(
            User,
            result.Value.Owner.Id,
            new PhotoOwnerOrAdminRequirement());

        if (!authorizationResult.Succeeded)
        {
            return Forbid();
        }

        ViewData["Filters"] = await _photoService.GetFiltersAsync(ct);
        return View(EditPhotoViewModel.FromDto(result.Value));
    }

    [Authorize]
    [HttpPost("photos/edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditPhotoViewModel viewModel, CancellationToken ct)
    {
        viewModel.Id = id;

        if (!ModelState.IsValid)
        {
            ViewData["Filters"] = await _photoService.GetFiltersAsync(ct);
            return View(viewModel);
        }

        var request = new UpdatePhotoRequest(
            viewModel.Filter,
            viewModel.Description,
            viewModel.Tags,
            viewModel.Manufacturer,
            viewModel.Model,
            viewModel.Iso,
            viewModel.Exposure,
            viewModel.Aperture,
            viewModel.FocalLength);

        var result = await _photoService.UpdateAsync(id, request, ct);
        if (result.IsFailure)
        {
            return result.Error!.Type switch
            {
                ErrorType.NotFound => NotFound(),
                ErrorType.Forbidden => Forbid(),
                ErrorType.Unauthorized => Challenge(),
                _ => await RedisplayEditErrorAsync(viewModel, result.Error.Message, ct),
            };
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize]
    [HttpPost("photos/delete/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var existing = await _photoService.GetByIdAsync(id, incrementViews: false, ct);
        if (existing.IsFailure)
        {
            return NotFound();
        }

        var ownerUserName = existing.Value.Owner.UserName;
        var result = await _photoService.DeleteAsync(id, ct);

        if (result.IsFailure)
        {
            return result.Error!.Type switch
            {
                ErrorType.NotFound => NotFound(),
                ErrorType.Forbidden => Forbid(),
                ErrorType.Unauthorized => Challenge(),
                _ => BadRequest(result.Error.Message),
            };
        }

        return RedirectToAction(nameof(UsersController.Details), "Users", new { userName = ownerUserName });
    }

    private async Task PopulateCreateViewDataAsync(CancellationToken ct)
    {
        ViewData["Filters"] = await _photoService.GetFiltersAsync(ct);
        ViewData["CurrentUser"] = await _userService.GetCurrentUserAsync(ct);
    }

    private async Task<IActionResult> RedisplayEditErrorAsync(
        EditPhotoViewModel model,
        string errorMessage,
        CancellationToken ct)
    {
        ModelState.AddModelError(string.Empty, errorMessage);
        ViewData["Filters"] = await _photoService.GetFiltersAsync(ct);
        return View(model);
    }
}
