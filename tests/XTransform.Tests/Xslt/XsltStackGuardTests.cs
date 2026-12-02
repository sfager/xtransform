using System.IO;
using System.Text;
using System.Threading;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P5-08: a recursion that would overflow the stack of the calling thread raises XTDE0810 instead of ending the process.</summary>
[TestFixture]
internal sealed class XsltStackGuardTests
{
    private const string Function =
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:f=\"urn:f\">" +
        "<xsl:function name=\"f:depth\" as=\"xs:integer\"><xsl:param name=\"n\" as=\"xs:integer\"/>" +
        "<xsl:sequence select=\"if ($n = 0) then 0 else 1 + f:depth($n - 1)\"/></xsl:function>" +
        "<xsl:template match=\"/\"><xsl:value-of select=\"f:depth(1000000)\"/></xsl:template></xsl:stylesheet>";

    private const string Template =
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">" +
        "<xsl:template match=\"/\"><xsl:call-template name=\"go\"><xsl:with-param name=\"n\" select=\"1000000\"/></xsl:call-template></xsl:template>" +
        "<xsl:template name=\"go\"><xsl:param name=\"n\"/><xsl:if test=\"$n gt 0\"><xsl:call-template name=\"go\"><xsl:with-param name=\"n\" select=\"$n - 1\"/></xsl:call-template></xsl:if></xsl:template></xsl:stylesheet>";

    // Runs on a thread with a small stack, with the depth limit raised out of reach, so that only the stack can stop it.
    private static string ErrorCodeOnSmallStack(string stylesheet)
    {
        string code = "no error";
        Thread worker = new Thread(
            () =>
            {
                try
                {
                    XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(stylesheet)).CreateTransformer();
                    transformer.MaxRecursionDepth = int.MaxValue;
                    using MemoryStream input = new MemoryStream(Encoding.UTF8.GetBytes("<doc/>"));
                    using MemoryStream output = new MemoryStream();
                    transformer.Transform(input, output);
                }
                catch (XTransformException ex)
                {
                    code = ex.ErrorCode.LocalName;
                }
            },
            512 * 1024);
        worker.Start();
        worker.Join();
        return code;
    }

    [Test]
    public void Transform_FunctionRecursionPastTheStack_RaisesXTDE0810()
    {
        // Arrange / Act
        string code = ErrorCodeOnSmallStack(Function);

        // Assert
        Assert.That(code, Is.EqualTo(XsltErrors.XTDE0810.LocalName));
    }

    [Test]
    public void Transform_TemplateRecursionPastTheStack_RaisesXTDE0810()
    {
        // Arrange / Act
        string code = ErrorCodeOnSmallStack(Template);

        // Assert
        Assert.That(code, Is.EqualTo(XsltErrors.XTDE0810.LocalName));
    }
}
