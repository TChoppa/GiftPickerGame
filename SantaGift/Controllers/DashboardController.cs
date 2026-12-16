using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SantaGift.DBContext;
using SantaGift.Models;

namespace SantaGift.Controllers
{
    public class DashboardController : Controller
    {
        private readonly RegisterDb _dbContext;
        public DashboardController(RegisterDb db)
        {
            _dbContext = db;
        }

        public IActionResult DashBoard()
        {
            if (HttpContext.Session.GetString("isAdmin") != "true")
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var userName = HttpContext.Session.GetString("UserName");
            var listParticipants = _dbContext.Participants.Where(x => x.UseName == userName).ToList();
            return View(listParticipants);
        }

        [HttpGet]
        public JsonResult GetParticipants()
        {
            try
            {
                var userName = HttpContext.Session.GetString("UserName");
                var listParticipants = _dbContext.Participants
                    .Where(x => x.UseName == userName)
                    .Select(x => new { id = x.Id, name = x.Name, employeeId = x.EmployeeId, address = x.Address })
                    .ToList();
                if(listParticipants!=null)
                {
                    return Json(listParticipants);
                }
                else
                {
                    return Json(new { success = false, message = "No Participants Found" });
                }
                
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpGet]
        public JsonResult GetParticipantsView()
        {
            try
            {
                var userName = HttpContext.Session.GetString("UserName");
                var listParticipants = (from participantView in _dbContext.ParticipantsView
                                        where participantView.UseName == userName
                                        join participant in _dbContext.Participants
                                            on new { participantView.Name, participantView.UseName }
                                            equals new { participant.Name, participant.UseName } into participants
                                        from participant in participants.DefaultIfEmpty()
                                        select new
                                        {
                                            id = participantView.Id,
                                            name = participantView.Name,
                                            address = participant == null ? "Office" : participant.Address
                                        }).ToList();
                if (listParticipants != null)
                {
                    return Json(listParticipants);
                }
                else
                {
                    return Json(new { success = false, message = "No Participants Found" });
                }

            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public JsonResult GetGiftSponsers()
        {
            try
            {
                var userName = HttpContext.Session.GetString("UserName");
                var listSponsers = _dbContext.GiftSponsers
                    .Where(x => x.UseName == userName)
                    .Select(x => new
                    {
                        id = x.Id,
                        sponser = x.Sponser,
                        picker = x.Picker,
                        giftPrice = x.GiftPrice,
                        address = _dbContext.Participants
                            .Where(participant => participant.UseName == x.UseName && participant.Name == x.Picker)
                            .Select(participant => participant.Address)
                            .FirstOrDefault() ?? "Office"
                    })
                    .ToList();
                if (listSponsers != null)
                {
                    return Json(listSponsers);
                }
                else
                {
                    return Json(new { success = false, message = "No Participants Found" });
                }

            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpPost]
        public IActionResult ClaimWinner(string sponser, decimal? giftPrice)
        {
            var teamId = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrWhiteSpace(teamId) || string.IsNullOrWhiteSpace(sponser))
            {
                return Json(new { success = false, message = "Your session expired or sponsor name is missing. Please log in again." });
            }

            if (giftPrice is null || giftPrice < 1000)
            {
                return Json(new { success = false, message = "The gift value must be at least ₹1,000." });
            }

            sponser = sponser.Trim();
            if (HttpContext.Session.GetString("isUser") == "true"
                && !string.Equals(HttpContext.Session.GetString("EmployeeName"), sponser, StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            using var transaction = _dbContext.Database.BeginTransaction(IsolationLevel.Serializable);

            var lockedParticipants = _dbContext.ParticipantsView
                .FromSqlInterpolated($"SELECT * FROM [ParticipantsView] WITH (UPDLOCK, HOLDLOCK) WHERE [UseName] = {teamId}")
                .ToList();

            var sponsorExists = _dbContext.Participants
                .Any(x => x.UseName == teamId && x.Name == sponser);
            if (!sponsorExists)
            {
                return Json(new { success = false, message = "Your name is not in this team's participant list." });
            }

            var previousResult = _dbContext.GiftSponsers
                .Where(x => x.UseName == teamId && x.Sponser == sponser)
                .OrderByDescending(x => x.Id)
                .Select(x => new { x.Picker, x.GiftPrice })
                .FirstOrDefault();
            if (previousResult != null)
            {
                var previousWinner = _dbContext.Participants
                    .Where(x => x.UseName == teamId && x.Name == previousResult.Picker)
                    .Select(x => new { x.Id, x.Name, x.Address })
                    .FirstOrDefault();

                return Json(new
                {
                    success = true,
                    alreadyPlayed = true,
                    winner = new
                    {
                        id = previousWinner?.Id ?? 0,
                        name = previousResult.Picker,
                        address = previousWinner?.Address ?? "Office"
                    },
                    giftPrice = previousResult.GiftPrice
                });
            }

            var candidates = lockedParticipants
                .Where(x => !string.Equals(x.Name, sponser, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (candidates.Count == 0)
            {
                return Json(new { success = false, message = "No valid participants remain to pick." });
            }

            var winner = candidates[Random.Shared.Next(candidates.Count)];
            var winnerAddress = _dbContext.Participants
                .Where(x => x.UseName == teamId && x.Name == winner.Name)
                .Select(x => x.Address)
                .FirstOrDefault() ?? "Office";

            _dbContext.ParticipantsView.Remove(winner);
            _dbContext.GiftSponsers.Add(new GiftSponsers
            {
                Sponser = sponser,
                Picker = winner.Name,
                UseName = teamId,
                isParticipant = true,
                GiftPrice = giftPrice.Value
            });
            _dbContext.SaveChanges();
            transaction.Commit();

            return Json(new
            {
                success = true,
                winner = new { id = winner.Id, name = winner.Name, address = winnerAddress },
                giftPrice = giftPrice.Value,
                wheelParticipants = candidates.Select(x => new { id = x.Id, name = x.Name, address = x.Name == winner.Name ? winnerAddress : "Office" })
            });
        }

        [HttpPost]
        public IActionResult EditParticipant(int id, string name)
        {
            if (HttpContext.Session.GetString("isAdmin") != "true")
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var userName = HttpContext.Session.GetString("UserName");
            var participant = _dbContext.Participants.FirstOrDefault(x => x.Id == id && x.UseName == userName);
            if (participant == null)
            {
                return Json(new { success = false, message = "Participant not found" });
            }

            participant.Name = name;
            _dbContext.SaveChanges();

            return Json(new { success = true, message = "Participant updated successfully" });
        }
        [HttpPost]
        public IActionResult EditParticipantView(string name , string oldName)
        {
            if (HttpContext.Session.GetString("isAdmin") != "true")
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var userName = HttpContext.Session.GetString("UserName");
            var participant = _dbContext.ParticipantsView.FirstOrDefault(x => x.Name == oldName && x.UseName== userName);
            if (participant == null)
            {
                return Json(new { success = false, message = "Participant not found" });
            }

            participant.Name = name;
            _dbContext.SaveChanges();

            return Json(new { success = true, message = "Participant updated successfully" });
        }

        [HttpPost]
        public IActionResult AddParticipant(string name, string employeeId, string addressType, string customAddress)
        {
            if (HttpContext.Session.GetString("isAdmin") != "true")
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrWhiteSpace(userName))
            {
                return Json(new { success = false, message = "Session expired. Please log in again." });
            }

            name = name?.Trim() ?? string.Empty;
            employeeId = employeeId?.Trim() ?? string.Empty;
            addressType = addressType?.Trim() ?? string.Empty;
            customAddress = customAddress?.Trim() ?? string.Empty;
            if (addressType != "Office" && addressType != "Custom")
            {
                return Json(new { success = false, message = "Choose Office or Custom for the address." });
            }

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Enter both a name and Employee ID." });
            }

            var address = addressType == "Custom" ? customAddress : "Office";
            if (addressType == "Custom" && string.IsNullOrWhiteSpace(customAddress))
            {
                return Json(new { success = false, message = "Enter the custom address." });
            }

            if (address.Length > 250)
            {
                return Json(new { success = false, message = "Address must be 250 characters or fewer." });
            }

            if (employeeId == "1234")
            {
                return Json(new { success = false, message = "That Employee ID is reserved for the admin." });
            }

            var employeeIdExists = _dbContext.Participants
                .Any(x => x.EmployeeId == employeeId && x.UseName == userName);
            if (employeeIdExists)
            {
                return Json(new { success = false, message = "That Employee ID is already in this team." });
            }

            var participantExists = _dbContext.Participants.Any(x => x.Name == name && x.UseName == userName)
                || _dbContext.ParticipantsView.Any(x => x.Name == name && x.UseName == userName);
            if (participantExists)
            {
                return Json(new { success = false, message = "Participant already exists." });
            }

            var participant = new Participants
            {
                Name = name,
                UseName = userName,
                EmployeeId = employeeId,
                Address = address
            };

            var participantView = new ParticipantsView
            {
                Name = name,
                UseName = userName,
                isParticipant = true
            };

            _dbContext.Participants.Add(participant);
            _dbContext.ParticipantsView.Add(participantView);
            _dbContext.SaveChanges();

            return Json(new { success = true, message = "Team member added successfully." });
        }

        [HttpPost]
        public IActionResult DeleteParticipant(int Id)
        {
            if (HttpContext.Session.GetString("isAdmin") != "true")
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var userName = HttpContext.Session.GetString("UserName");
            var isDelete = _dbContext.Participants.Where(x => x.Id == Id && x.UseName == userName).FirstOrDefault();
            if(isDelete != null)
            {
                _dbContext.Participants.Remove(isDelete);
                _dbContext.SaveChanges();
                return Json(new { success = true, message = "Participant Deleted successfully" });
            }
            else
            {
                return Json(new { success = true, message = "Participant Was Not Deleted" });
            }
               

        }
        [HttpPost]
        public IActionResult DeleteParticipantViews(string name)
        {
            if (HttpContext.Session.GetString("isAdmin") != "true")
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
            {
                return Json(new { success = false, message = "Session expired. Please login again." });
            }
            var isDelete = _dbContext.ParticipantsView.Where(x => x.Name.Trim() == name && x.UseName == userName).FirstOrDefault();
            var isDeleteSponser = _dbContext.GiftSponsers.Where(s => s.Sponser == name && s.UseName == userName).FirstOrDefault();
            if (isDelete != null)
            {
                _dbContext.ParticipantsView.Remove(isDelete);
                _dbContext.SaveChanges();
                return Json(new { success = true, message = "Participant Deleted successfully" });
            }
            else if (isDeleteSponser != null)
            {
                _dbContext.GiftSponsers.Remove(isDeleteSponser);
                _dbContext.SaveChanges();
                return Json(new { success = true, message = "Participant Deleted successfully" });
            }
            else
            {
                return Json(new { success = true, message = "Participant Was Not Deleted" });
            }


        }
        [HttpPost]
        public IActionResult DeleteSponser(int Id)
        {
            var isDelete = _dbContext.GiftSponsers.Where(x => x.Id == Id).FirstOrDefault();
            if (isDelete != null)
            {
                _dbContext.GiftSponsers.Remove(isDelete);
                _dbContext.SaveChanges();
                return Json(new { success = true, message = "Participant Deleted successfully" });
            }
            else
            {
                return Json(new { success = true, message = "Participant Was Not Deleted" });
            }


        }
    }
}
