 using GroomMate.Models;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web.Mvc;

namespace GroomMate.Controllers
{
    [Authorize(Roles = "Admin")] // Secures the entire controller for Admin access only
    public class AdminController : Controller
    {
        private readonly GroomMateContext db = new GroomMateContext();

        // POST: Admin/AssignStaff
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AssignStaff(int appointmentId, int staffId)
        {
            // Find the appointment to be updated
            var appointment = db.Appointments.Find(appointmentId);
            if (appointment == null)
            {
                return HttpNotFound();
            }

            if (appointment.Status == "Cancelled" || appointment.Status == "Completed")
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "Cannot assign staff to a cancelled or completed appointment.");
            }

            // Find the staff member to assign
            var staff = db.Users.FirstOrDefault(u => u.UserID == staffId && u.Role.RoleName == "Staff");
            if (staff == null)
            {
                // If a non-staff user is selected, return an error
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "Invalid staff member selected.");
            }

            // Update the appointment with the selected staff ID
            appointment.StaffId = staffId;
            db.SaveChanges();

            // Send email notification to customer about staff assignment
            GroomMate.Security.EmailService.SendAppointmentNotification(appointment.AppointmentID, "Assigned");

            // Redirect back to the Admin Dashboard to see the change
            return RedirectToAction("AdminDashboard", "Dashboard");
        }

        // POST: Admin/ConfirmAppointment/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ConfirmAppointment(int id)
        {
            var appointment = db.Appointments.Find(id);
            if (appointment == null)
            {
                return HttpNotFound();
            }

            if (appointment.Status != "Pending")
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "Only pending appointments can be confirmed.");
            }

            // Change the status and save
            appointment.Status = "Confirmed";
            db.SaveChanges();

            // Send email notification to customer about confirmation
            GroomMate.Security.EmailService.SendAppointmentNotification(appointment.AppointmentID, "Confirmed");

            return RedirectToAction("AdminDashboard", "Dashboard");
        }

        // ================= SERVICE MANAGEMENT =================

        public ActionResult ManageServices()
        {
            var services = db.Services.ToList();
            return View(services);
        }

        [HttpGet]
        public ActionResult AddService()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddService(Service model)
        {
            if (ModelState.IsValid)
            {
                if (model.Price < 0)
                {
                    ModelState.AddModelError("Price", "Price cannot be negative.");
                    return View(model);
                }
                
                db.Services.Add(model);
                db.SaveChanges();
                return RedirectToAction("ManageServices");
            }
            return View(model);
        }

        [HttpGet]
        public ActionResult EditService(int? id)
        {
            if (id == null) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            var service = db.Services.Find(id);
            if (service == null) return HttpNotFound();
            return View(service);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult EditService(Service model)
        {
            if (ModelState.IsValid)
            {
                if (model.Price < 0)
                {
                    ModelState.AddModelError("Price", "Price cannot be negative.");
                    return View(model);
                }

                db.Entry(model).State = EntityState.Modified;
                db.SaveChanges();
                return RedirectToAction("ManageServices");
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RemoveService(int id)
        {
            var service = db.Services.Find(id);
            if (service == null) return HttpNotFound();
            
            // Check for dependent appointments
            bool hasAppointments = db.Appointments.Any(a => a.ServiceID == id);
            if (hasAppointments)
            {
                // Soft delete by making it inactive instead of hard deleting to preserve historical records
                service.IsActive = false;
                db.SaveChanges();
                TempData["Message"] = "Service made inactive because it has historical appointments.";
            }
            else
            {
                db.Services.Remove(service);
                db.SaveChanges();
                TempData["Message"] = "Service successfully removed.";
            }

            return RedirectToAction("ManageServices");
        }

        // ================= STAFF MANAGEMENT =================

        public ActionResult ManageStaff()
        {
            var staffRole = db.Roles.FirstOrDefault(r => r.RoleName == "Staff");
            if (staffRole == null) return new HttpStatusCodeResult(HttpStatusCode.InternalServerError, "Staff role not found");

            var staffMembers = db.Users.Where(u => u.RoleID == staffRole.RoleID && !u.IsDeleted).ToList();
            return View(staffMembers);
        }

        [HttpGet]
        public ActionResult AddStaff()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddStaff(User model)
        {
            if (ModelState.IsValid)
            {
                if (db.Users.Any(u => u.Username.ToLower() == model.Username.ToLower()))
                {
                    ModelState.AddModelError("Username", "Username is already taken.");
                    return View(model);
                }

                var staffRole = db.Roles.FirstOrDefault(r => r.RoleName == "Staff");
                if (staffRole == null) return new HttpStatusCodeResult(HttpStatusCode.InternalServerError, "Staff role not found");

                model.RoleID = staffRole.RoleID;
                model.IsDeleted = false;

                db.Users.Add(model);
                db.SaveChanges();
                return RedirectToAction("ManageStaff");
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RemoveStaff(int id)
        {
            var staff = db.Users.Find(id);
            if (staff == null) return HttpNotFound();

            bool hasAppointments = db.Appointments.Any(a => a.StaffId == id);
            if (hasAppointments)
            {
                // Soft delete
                staff.IsDeleted = true;
                db.SaveChanges();
                TempData["Message"] = "Staff marked as deleted (cannot hard delete due to existing appointments).";
            }
            else
            {
                db.Users.Remove(staff);
                db.SaveChanges();
                TempData["Message"] = "Staff successfully removed.";
            }

            return RedirectToAction("ManageStaff");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
