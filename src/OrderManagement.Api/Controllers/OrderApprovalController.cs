using Microsoft.AspNetCore.Mvc;

namespace OrderManagement.Api.Controllers;

public class OrderApprovalController : Controller
{
    // GET
    public IActionResult Index()
    {
        return View();
    }
}