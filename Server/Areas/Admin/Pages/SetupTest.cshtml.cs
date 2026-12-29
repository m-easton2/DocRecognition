using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StratusDocRecognition.Server.Areas.Admin.Pages
{
    public class SetupTestModel : PageModel
    {
        public string SetupResult { get; set; }

        public void OnGet()
        {
            SetupResult = "Probably!";
        }
    }
}
