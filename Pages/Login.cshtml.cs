using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Model;
using WebApplication1.ViewModels;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WebApplication1.Pages
{
    public class LoginModel : PageModel
    {
        [BindProperty]
        public Login LModel { get; set; }

        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly UserManager<ApplicationUser> userManager;
        private readonly AuthDbContext _context;
        private readonly IConfiguration _configuration;

        public LoginModel(SignInManager<ApplicationUser> signInManager,
                          UserManager<ApplicationUser> userManager,
                          AuthDbContext context,
                          IConfiguration configuration)
        {
            this.signInManager = signInManager;
            this.userManager = userManager;
            this._context = context;
            this._configuration = configuration;
        }

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            if (ModelState.IsValid)
            {
                // 1. reCAPTCHA
                var captchaResponse = Request.Form["g-recaptcha-response"];
                var secretKey = _configuration["GoogleReCaptcha:SecretKey"];
                var apiUrl = $"https://www.google.com/recaptcha/api/siteverify?secret={secretKey}&response={captchaResponse}";

                using (var httpClient = new HttpClient())
                {
                    try
                    {
                        var response = await httpClient.GetStringAsync(apiUrl);
                        var jsonResponse = JsonNode.Parse(response);
                        var success = jsonResponse["success"]?.GetValue<bool>();
                        var score = jsonResponse["score"]?.GetValue<double>();

                        if (success != true || score < 0.5)
                        {
                            ModelState.AddModelError("", "Bot detected. Please try again.");
                            return Page();
                        }
                    }
                    catch { }
                }

                var user = await userManager.FindByEmailAsync(LModel.Email);
                if (user != null)
                {
                    // FIX 1: Check if already locked out BEFORE checking password
                    if (await userManager.IsLockedOutAsync(user))
                    {
                        ModelState.AddModelError("", "Your account is locked out. Please try again later.");
                        return Page();
                    }

                    if (await userManager.CheckPasswordAsync(user, LModel.Password))
                    {
                        // SUCCESS! Reset the failure count since they got it right
                        await userManager.ResetAccessFailedCountAsync(user);

                        // A. Max Password Age
                        var maxPasswordAge = TimeSpan.FromMinutes(5);
                        if (DateTime.Now > user.LastPasswordChangedDate.Add(maxPasswordAge))
                        {
                            await signInManager.SignInAsync(user, false);
                            return RedirectToPage("ChangePassword");
                        }

                        // B. Single Session
                        await userManager.UpdateSecurityStampAsync(user);

                        // C. PREPARE FOR 2FA
                        if (user.TwoFactorEnabled)
                        {
                            await signInManager.SignOutAsync();
                            await signInManager.ForgetTwoFactorClientAsync();
                            var result2FA = await signInManager.PasswordSignInAsync(user, LModel.Password, LModel.RememberMe, lockoutOnFailure: true);
                            if (result2FA.RequiresTwoFactor)
                            {
                                return RedirectToPage("LoginTwoStep", new { rememberMe = LModel.RememberMe });
                            }
                        }

                        // D. NORMAL LOGIN
                        await signInManager.SignOutAsync();
                        var result = await signInManager.PasswordSignInAsync(user, LModel.Password, LModel.RememberMe, lockoutOnFailure: true);
                        if (result.Succeeded)
                        {
                            var auditLog = new AuditLog
                            {
                                UserId = user.Email,
                                Action = "Login",
                                Timestamp = DateTime.Now
                            };
                            _context.AuditLogs.Add(auditLog);
                            await _context.SaveChangesAsync();
                            return RedirectToPage("Index");
                        }
                    }
                    else
                    {
                        // FIX 2: PASSWORD IS WRONG -> Tell DB to count the failure!
                        await userManager.AccessFailedAsync(user);

                        // Check if that last failure just locked them out
                        if (await userManager.IsLockedOutAsync(user))
                        {
                            ModelState.AddModelError("", "Your account is locked out. Please try again later.");
                            return Page();
                        }
                    }
                }

                ModelState.AddModelError("", "Username or Password incorrect");
            }
            return Page();
        }
    }
}