using GroomMate.Models;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security; // Required for FormsAuthentication

namespace GroomMate.Controllers
{
    public class AccountController : Controller
    {
        private readonly GroomMateContext db = new GroomMateContext();

        // GET: Account/Register
        [HttpGet]
        public ActionResult Register()
        {
            return View();
        }

        // POST: Account/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(User user)
        {
            if (ModelState.IsValid)
            {
                if (db.Users.Any(u => u.Username.ToLower() == user.Username.ToLower()))
                {
                    ModelState.AddModelError("Username", "This username is already taken.");
                    return View(user);
                }

                var customerRole = db.Roles.FirstOrDefault(r => r.RoleName == "Customer");
                if (customerRole == null)
                {
                    ModelState.AddModelError("", "A system configuration error occurred.");
                    return View(user);
                }

                user.RoleID = customerRole.RoleID;
                user.IsDeleted = false;

                db.Users.Add(user);
                db.SaveChanges();

                // *** AUTO LOGIN AFTER REGISTRATION ***
                // Fetch the saved user with Role for session
                var savedUser = db.Users.Include(u => u.Role).FirstOrDefault(u => u.UserID == user.UserID);
                
                if (savedUser != null)
                {
                    // Authenticate
                    FormsAuthentication.SetAuthCookie(savedUser.Username, false);

                    // Set Session
                    Session["UserID"] = savedUser.UserID;
                    Session["Username"] = savedUser.Username;
                    Session["Role"] = savedUser.Role.RoleName;

                    return RedirectToAction("CustomerDashboard", "Dashboard");
                }

                return RedirectToAction("Login", "Account");
            }
            return View(user);
        }

        // *** START: NEW LOGIN/LOGOUT ACTIONS ***

        // GET: Account/Login
        [HttpGet]
        public ActionResult Login(string returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // POST: Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(LoginViewModel model, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                // Find the user in the database
                string inputUsername = model.Username?.Trim() ?? string.Empty;
                var user = db.Users.Include(u => u.Role) // Eagerly load the Role
                                   .FirstOrDefault(u => (u.Username.ToLower() == inputUsername.ToLower()
                                                      || u.Email.ToLower() == inputUsername.ToLower())
                                                      && u.Password == model.Password && !u.IsDeleted);

                if (user != null)
                {
                    // Set authentication cookie using database username
                    FormsAuthentication.SetAuthCookie(user.Username, model.RememberMe);

                    // Store user details in session for easy access
                    Session["UserID"] = user.UserID;
                    Session["Username"] = user.Username;
                    Session["Role"] = user.Role.RoleName;

                    // Redirect to the originally requested page, or a dashboard
                    if (Url.IsLocalUrl(returnUrl))
                    {
                        return Redirect(returnUrl);
                    }

                    // Redirect based on user role
                    switch (user.Role.RoleName)
                    {
                        case "Admin":
                            return RedirectToAction("AdminDashboard", "Dashboard");
                        case "Staff":
                            return RedirectToAction("StaffDashboard", "Dashboard");
                        default: // Customer
                            return RedirectToAction("CustomerDashboard", "Dashboard");
                    }
                }
                else
                {
                    ModelState.AddModelError("", "Invalid username or password.");
                }
            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        // POST: /Account/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            Session.Abandon(); // Clears the session
            return RedirectToAction("Index", "Home");
        }

        // GET: /Account/SwitchAccount
        [HttpGet]
        public ActionResult SwitchAccount()
        {
            FormsAuthentication.SignOut();
            Session.Abandon(); // Clears the session
            return RedirectToAction("Login", "Account");
        }

        // *** FORGOT PASSWORD ACTIONS ***

        [HttpGet]
        public ActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ForgotPassword(string emailOrUsername)
        {
            if (string.IsNullOrWhiteSpace(emailOrUsername))
            {
                ModelState.AddModelError("", "Please enter your email or username.");
                return View();
            }

            var user = db.Users.FirstOrDefault(u => !u.IsDeleted && (u.Email.ToLower() == emailOrUsername.ToLower() || u.Username.ToLower() == emailOrUsername.ToLower()));
            if (user != null)
            {
                user.ResetToken = System.Guid.NewGuid().ToString("N");
                user.ResetTokenExpiry = System.DateTime.UtcNow.AddHours(1);
                db.SaveChanges();

                string resetUrl = Url.Action("ResetPassword", "Account", new { token = user.ResetToken }, Request.Url.Scheme);
                GroomMate.Security.EmailService.SendPasswordResetEmail(user.Email, resetUrl);
            }

            TempData["Message"] = "If your account exists, a password reset link has been sent to your email.";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public ActionResult ResetPassword(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return new HttpStatusCodeResult(System.Net.HttpStatusCode.BadRequest, "Invalid token.");

            var user = db.Users.FirstOrDefault(u => u.ResetToken == token && u.ResetTokenExpiry > System.DateTime.UtcNow);
            if (user == null)
            {
                TempData["Error"] = "The password reset link is invalid or has expired.";
                return RedirectToAction("Login");
            }

            ViewBag.Token = token;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ResetPassword(string token, string newPassword, string confirmPassword)
        {
            if (string.IsNullOrWhiteSpace(token)) return new HttpStatusCodeResult(System.Net.HttpStatusCode.BadRequest, "Invalid token.");
            if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
            {
                ModelState.AddModelError("", "Passwords do not match or are invalid.");
                ViewBag.Token = token;
                return View();
            }

            var user = db.Users.FirstOrDefault(u => u.ResetToken == token && u.ResetTokenExpiry > System.DateTime.UtcNow);
            if (user == null)
            {
                TempData["Error"] = "The password reset link is invalid or has expired.";
                return RedirectToAction("Login");
            }

            user.Password = newPassword;
            user.ResetToken = null;
            user.ResetTokenExpiry = null;
            db.SaveChanges();

            TempData["Message"] = "Your password has been reset successfully. You can now log in.";
            return RedirectToAction("Login");
        }

        // *** END: NEW LOGIN/LOGOUT ACTIONS ***

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // A simple ViewModel for the login page
    public class LoginViewModel
    {
        public string Username { get; set; }
        public string Password { get; set; }
        public bool RememberMe { get; set; }
    }
}
