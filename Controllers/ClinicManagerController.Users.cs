using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

public partial class ClinicManagerController
{
    public async Task<IActionResult> Users()
    {
        if (!IsClinicManager() || !_context.CurrentClinicId.HasValue) return Forbid();
        var clinicId = _context.CurrentClinicId.Value;
        return View(new ClinicDetails
        {
            Managers = await _context.UserInfos.AsNoTracking().Where(u => u.ClinicId == clinicId && u.RoleId != 1).ToListAsync(),
            Doctors = await _context.DoctorInfos.AsNoTracking().Where(u => u.ClinicId == clinicId).ToListAsync(),
            Assistants = await _context.DoctorAssists.AsNoTracking().Where(u => u.ClinicId == clinicId).ToListAsync(),
            Receptionists = await _context.DoctorReceptions.AsNoTracking().Where(u => u.ClinicId == clinicId).ToListAsync()
        });
    }

    private async Task<IClinicOwned?> FindClinicAccount(string accountType, int accountId)
    {
        var clinicId = _context.CurrentClinicId;
        return accountType switch
        {
            "Manager" => await _context.UserInfos.SingleOrDefaultAsync(u => u.Id == accountId && u.ClinicId == clinicId && u.RoleId != 1),
            "Doctor" => await _context.DoctorInfos.SingleOrDefaultAsync(u => u.Id == accountId && u.ClinicId == clinicId),
            "Assistant" => await _context.DoctorAssists.SingleOrDefaultAsync(u => u.Id == accountId && u.ClinicId == clinicId),
            "Reception" => await _context.DoctorReceptions.SingleOrDefaultAsync(u => u.Id == accountId && u.ClinicId == clinicId),
            _ => null
        };
    }

    private void SetPasswordAccountName(IClinicOwned account) => ViewBag.AccountName = account switch
    {
        UserInfo u => u.UserName,
        DoctorInfo d => d.LoginUsername ?? d.DoctorName,
        DoctorAssist a => a.LoginUsername ?? a.AssistName,
        DoctorReception r => r.LoginUsername ?? r.ReceptionName,
        _ => ""
    };

    [HttpGet]
    public async Task<IActionResult> ChangePassword(string accountType, int accountId)
    {
        if (!IsClinicManager() || !_context.CurrentClinicId.HasValue) return Forbid();
        var account = await FindClinicAccount(accountType, accountId);
        if (account == null) return NotFound();
        SetPasswordAccountName(account);
        return View(new ClinicPasswordUpdate { AccountType = accountType, AccountId = accountId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ClinicPasswordUpdate update)
    {
        if (!IsClinicManager() || !_context.CurrentClinicId.HasValue) return Forbid();
        var account = await FindClinicAccount(update.AccountType, update.AccountId);
        if (account == null) return NotFound();
        if (System.Text.Encoding.UTF8.GetByteCount(update.NewPassword ?? "") > 72)
            ModelState.AddModelError(nameof(update.NewPassword), "Password must not exceed 72 UTF-8 bytes.");
        if (!ModelState.IsValid)
        {
            SetPasswordAccountName(account);
            return View(update);
        }
        var hash = BCrypt.Net.BCrypt.HashPassword(update.NewPassword);
        switch (account)
        {
            case UserInfo u: u.UserPassword = hash; break;
            case DoctorInfo d:
                d.LoginPassword = hash;
                d.PasswordResetToken = null;
                d.PasswordResetTokenExpiry = null;
                break;
            case DoctorAssist a: a.LoginPassword = hash; break;
            case DoctorReception r: r.LoginPassword = hash; break;
        }
        await _context.SaveChangesAsync();
        TempData["Success"] = "Account password changed successfully.";
        return RedirectToAction(nameof(Users));
    }
}
