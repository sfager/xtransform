using System;
using Microsoft.AspNetCore.Mvc;
using XTransform.Web.Models;

namespace XTransform.Web.Controllers;

/// <summary>
/// Displays the XSLT transformation test page.
/// </summary>
public sealed class HomeController : Controller
{
    /// <summary>
    /// Displays the transformation form.
    /// </summary>
    /// <returns>The transformation test page.</returns>
    public IActionResult Index()
    {
        return View(new XsltTestPageViewModel
        {
            XmlSource = SampleData.Xml,
            XsltStylesheet = SampleData.Xslt,
        });
    }
}
