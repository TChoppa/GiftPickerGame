using Microsoft.AspNetCore.Mvc;
using SantaGift.DBContext;
using SantaGift.Models;
using System.Runtime.CompilerServices;
using System.Xml;

namespace SantaGift.Controllers
{
    public class SantaHomeController : Controller
    {
        private readonly RegisterDb _dbContext;
        public SantaHomeController(RegisterDb db)
        {
            _dbContext = db;
        }

        [HttpGet]
        public IActionResult UsersList()
        {
            var userList = _dbContext.registers.ToList();
            return View(userList); // This will render Register.cshtml
        }

        [HttpGet]
        public IActionResult _Registe_Login()
        {
            return View("_Registe_Login");
        }
        [HttpPost]
        public IActionResult Register(Register model)
        {
            // Check if user already exists
            try
            {
                if (model != null)
                {
                    if (_dbContext.registers.Any(u => u.UserName == model.UserName))
                    {
                        return Json(new { success = false, message = "Duplicate user" });
                    }

                    _dbContext.registers.Add(model);
                    _dbContext.SaveChanges();

                    return Json(new { success = true, message = "Registered successfully" });
                }
                else
                {
                    return Json(new { success = false, message = "Invalid Request" });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }

         }

        [HttpPost]
        public IActionResult Login(string employeeId)
        {
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Enter your Employee ID." });
            }

            employeeId = employeeId.Trim();
            HttpContext.Session.Clear();

            if (employeeId == "1234")
            {
                HttpContext.Session.SetString("isAdmin", "true");
                HttpContext.Session.SetString("UserName", employeeId);
                return Json(new { success = true, message = "Admin login successful", redirectUrl = Url.Action("PlayGame", "PlayGame") });
            }

            var employee = _dbContext.Participants
                .Where(x => x.EmployeeId == employeeId)
                .Select(x => new { x.Name, x.UseName })
                .FirstOrDefault();

            if (employee == null)
            {
                return Json(new { success = false, message = "Employee ID not found. Contact your admin." });
            }

            HttpContext.Session.SetString("isUser", "true");
            HttpContext.Session.SetString("UserName", employee.UseName);
            HttpContext.Session.SetString("EmployeeId", employeeId);
            HttpContext.Session.SetString("EmployeeName", employee.Name);

            return Json(new { success = true, message = "Login successful", redirectUrl = Url.Action("PlayGame", "PlayGame") });
        }
    }
}
