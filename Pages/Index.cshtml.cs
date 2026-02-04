using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Model;

namespace WebApplication1.Pages
{
    [Authorize] // 1. Force user to login to see this page
    public class IndexModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IDataProtector _protector;

        public ApplicationUser CurrentUser { get; set; }
        public string DecryptedCreditCard { get; set; }

        public IndexModel(UserManager<ApplicationUser> userManager, IDataProtectionProvider provider)
        {
            _userManager = userManager;
            // 2. Create the exact same protector as in Register.cshtml.cs
            _protector = provider.CreateProtector("CreditCardProtector");
        }

        public async Task<IActionResult> OnGetAsync()
        {
            // 3. Get the currently logged-in user
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            CurrentUser = user;

            // 4. Decrypt the Credit Card
            try
            {
                DecryptedCreditCard = _protector.Unprotect(user.CreditCard);
            }
            catch
            {
                DecryptedCreditCard = "Error decrypting card";
            }

            return Page();
        }
    }
}