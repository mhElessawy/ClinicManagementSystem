using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

public class ClinicPasswordUpdate
{
    public int AccountId { get; set; }
    [Required]
    public string AccountType { get; set; } = "";
    [Required, StringLength(72, MinimumLength = 8), DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}
