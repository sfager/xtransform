using System;
using System.Text;
using System.Xml;
using System.Xml.Xsl;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using XTransform.Service;
using XTransform.Web.Models;

namespace XTransform.Web.Controllers;

/// <summary>
/// Provides HTTP operations for transforming XML documents with XSLT stylesheets.
/// </summary>
[ApiController]
[Route("api/xslt")]
public sealed partial class XsltController : ControllerBase
{
    private readonly IXsltService _xsltService;
    private readonly ILogger<XsltController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="XsltController"/> class.
    /// </summary>
    /// <param name="xsltService">The XSLT transformation service.</param>
    /// <param name="logger">The logger for controller operations and failures.</param>
    public XsltController(IXsltService xsltService, ILogger<XsltController> logger)
    {
        _xsltService = xsltService ?? throw new ArgumentNullException(nameof(xsltService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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
            LogXmlTransformationFailed(_logger, exception);
            return BadRequest(exception.Message);
        }
        catch (XsltException exception)
        {
            LogXsltTransformationFailed(_logger, exception);
            return BadRequest(exception.Message);
        }
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "XML transformation failed.")]
    private static partial void LogXmlTransformationFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "XSLT transformation failed.")]
    private static partial void LogXsltTransformationFailed(ILogger logger, Exception exception);
}
