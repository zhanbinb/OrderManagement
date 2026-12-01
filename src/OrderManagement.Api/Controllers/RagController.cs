using Microsoft.AspNetCore.Mvc;

namespace OrderManagement.Api.Controllers;

public class RagController : Controller
{
    // GET
    public IActionResult Index()
    {
        return View();
    }
}