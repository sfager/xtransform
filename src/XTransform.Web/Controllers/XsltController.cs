using System;
using System.Text;
using System.Xml;
using System.Xml.Xsl;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using XTransform.Service;
using XTransform.Web.Models;

namespace XTransform.Web.Controllers;

/// <summary>
/// Provides HTTP operations for transforming XML documents with XSLT stylesheets.
/// </summary>
[ApiController]
[Route("api/xslt")]
public sealed class XsltController : ControllerBase
{
    private readonly IXsltService _xsltService;

    /// <summary>
    /// Initializes a new instance of the <see cref="XsltController"/> class.
    /// </summary>
    /// <param name="xsltService">The XSLT transformation service.</param>
    public XsltController(IXsltService xsltService)
    {
        _xsltService = xsltService ?? throw new ArgumentNullException(nameof(xsltService));
    }

    /// <summary>
    /// Transforms an XML source document using an XSLT stylesheet.
    /// </summary>
    /// <param name="request">The XML source and XSLT stylesheet.</param>
    /// <returns>The transformed XML document, or a bad request response.</returns>
    [HttpPost("transform")]
    [Consumes("application/json")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(XsltTransformResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<XsltTransformResponse> Transform([FromBody] XsltTransformRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Xml))
        {
            return BadRequest("The xml field is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Xslt))
        {
            return BadRequest("The xslt field is required.");
        }

        try
        {
            string result = _xsltService.Transform(request.Xml, request.Xslt);
            return Ok(new XsltTransformResponse { Result = result });
        }
        catch (XmlException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (XsltException exception)
        {
            return BadRequest(exception.Message);
        }
    }
}
