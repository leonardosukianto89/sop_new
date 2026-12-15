using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Setup;
using SOPMODEL.Entities;
using SOPMODEL.Setup;

namespace SOP.Pages.Setup;

public sealed class IndexModel(
    SetupWizardService setupWizard,
    UserManager<ApplicationUser> userManager) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public SetupWizardState State { get; private set; } =
        new(false, false, SetupWizardModes.Pending, false);

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Pilih Production atau Demo.")]
        public string Mode { get; set; } = SetupWizardModes.Production;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        State = await setupWizard.GetStateAsync();
        if (!State.IsRequired)
        {
            return RedirectToTarget();
        }

        if (!await CanCurrentUserRunSetupAsync())
        {
            return Forbid();
        }

        Input.Mode = SetupWizardModes.Production;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        State = await setupWizard.GetStateAsync();
        if (!State.IsRequired)
        {
            return RedirectToTarget();
        }

        if (!await CanCurrentUserRunSetupAsync())
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await userManager.GetUserAsync(User);
        var result = await setupWizard.CompleteAsync(
            Input.Mode,
            user?.Id);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.ErrorMessage ?? "Setup awal gagal diselesaikan.");
            return Page();
        }

        TempData["SuccessMessage"] = Input.Mode == SetupWizardModes.Demo
            ? "Setup demo selesai. Dataset demo otomatis sudah tersedia."
            : "Setup production selesai. Database siap diisi data operasional.";
        return RedirectToTarget();
    }

    private async Task<bool> CanCurrentUserRunSetupAsync()
    {
        var user = await userManager.GetUserAsync(User);
        return user is not null &&
            (user.IsBuiltinAdmin ||
             await userManager.IsInRoleAsync(user, "Administrator"));
    }

    private IActionResult RedirectToTarget()
    {
        var target = Url.IsLocalUrl(ReturnUrl)
            ? ReturnUrl!
            : Url.Page("/Index")!;
        if (target.StartsWith("/Setup", StringComparison.OrdinalIgnoreCase))
        {
            target = Url.Page("/Index")!;
        }

        return LocalRedirect(target);
    }
}
