namespace StratusDocRecognition.Server.Code.RazorPages
{
    public class ViewData
    {
        public static void PrepareStratusViewData(Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary ViewData)
        {
            //Stratus
            ViewData.Add("PageMenu", null);         //avoids getting a ViewBag.PageMenu doesn't exist
            ViewData.Add("PageMenuParams", null);
        }
    }
}
