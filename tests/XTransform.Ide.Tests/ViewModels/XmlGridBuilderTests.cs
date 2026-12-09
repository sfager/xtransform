using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class XmlGridBuilderTests
{
    private static string[] L(params string[] values) => values;

    private static readonly string[] s_itemHeaders = { "@id", "name", "qty" };
    private static readonly string[] s_unionHeaders = { "@id", "name", "@flag", "qty" };

    private static XElement Load(string xml) => XDocument.Parse(xml, LoadOptions.SetLineInfo).Root!;

    [Test]
    public void Build_RepeatedChildren_RowsAreTheRepeatsAndColumnsFollowTheirContent()
    {
        // Arrange
        XElement root = Load("<inv><item id=\"1\"><name>A</name><qty>2</qty></item><item id=\"2\"><name>B</name><qty>3</qty></item><note/></inv>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Columns.Select(c => c.Header), Is.EqualTo(s_itemHeaders));
        Assert.That(data.Rows, Has.Count.EqualTo(2));
        Assert.That(data.Rows[1].Cells.Select(c => c.Text), Is.EqualTo(L("2", "B", "3")));
        Assert.That(data.Rows[0].Cells[0].Kind, Is.EqualTo(GridCellKind.Attribute));
        Assert.That(data.Rows[0].Cells[1].Kind, Is.EqualTo(GridCellKind.Element));
    }

    [Test]
    public void Build_RowsDifferInContent_ColumnsAreTheUnionInFirstSeenOrderAndGapsAreMissing()
    {
        // Arrange
        XElement root = Load("<r><i id=\"1\"><name>A</name></i><i id=\"2\" flag=\"y\"><qty>5</qty></i></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Columns.Select(c => c.Header), Is.EqualTo(s_unionHeaders));
        Assert.That(data.Rows[0].Cells[2].Kind, Is.EqualTo(GridCellKind.Missing));
        Assert.That(data.Rows[1].Cells[1].Kind, Is.EqualTo(GridCellKind.Missing));
        Assert.That(data.Rows[1].Cells[2].Text, Is.EqualTo("y"));
    }

    [Test]
    public void Build_TwoRepeatedNames_UsesTheMoreCommonOne()
    {
        // Arrange
        XElement root = Load("<r><a/><b x=\"1\"/><b x=\"2\"/><b x=\"3\"/><a/></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Rows, Has.Count.EqualTo(3));
        Assert.That(data.Rows.All(r => r.Element.Name.LocalName == "b"), Is.True);
    }

    [Test]
    public void Build_NothingRepeats_EveryChildIsARowWithAnElementNameColumn()
    {
        // Arrange
        XElement root = Load("<config><db host=\"h\"/><log level=\"3\"/></config>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Columns.Select(c => c.Header), Is.EqualTo(L("(element)", "@host", "@level")));
        Assert.That(data.Rows.Select(r => r.Cells[0].Text), Is.EqualTo(L("db", "log")));
    }

    [Test]
    public void Build_ChildWithElements_IsASummaryThatDrillsIntoIt()
    {
        // Arrange
        XElement root = Load("<r><i><addr><street>s</street><city>c</city></addr></i><i><addr/></i></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        GridCellViewModel cell = data.Rows[0].Cells[0];
        Assert.That(cell.Kind, Is.EqualTo(GridCellKind.Summary));
        Assert.That(cell.Text, Is.EqualTo("{2 children}"));
        Assert.That(cell.DrillTarget!.Name.LocalName, Is.EqualTo("addr"));
        Assert.That(data.Rows[1].Cells[0].Kind, Is.EqualTo(GridCellKind.Element));
    }

    [Test]
    public void Build_SeveralChildrenWithTheSameName_AreASummaryDrillingIntoTheRow()
    {
        // Arrange
        XElement root = Load("<r><i><tag>a</tag><tag>b</tag></i><i><tag>c</tag></i></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Rows[0].Cells[0].Text, Is.EqualTo("{2 x tag}"));
        Assert.That(data.Rows[0].Cells[0].DrillTarget, Is.SameAs(data.Rows[0].Element));
        Assert.That(data.Rows[1].Cells[0].Text, Is.EqualTo("c"));
    }

    [Test]
    public void Build_CDataChild_IsASummaryWithoutDrillTarget()
    {
        // Arrange
        XElement root = Load("<r><i><c><![CDATA[x<y]]></c></i><i><c>z</c></i></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Rows[0].Cells[0].Text, Is.EqualTo("{CDATA}"));
        Assert.That(data.Rows[0].Cells[0].DrillTarget, Is.Null);
    }

    [Test]
    public void Build_RowsOfSimpleValues_HaveATextColumn()
    {
        // Arrange
        XElement root = Load("<r><tag>a</tag><tag>b</tag></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Columns.Select(c => c.Header), Is.EqualTo(L("(text)")));
        Assert.That(data.Rows.Select(r => r.Cells[0].Text), Is.EqualTo(L("a", "b")));
        Assert.That(data.Rows[0].Cells[0].Kind, Is.EqualTo(GridCellKind.Text));
    }

    [Test]
    public void Build_Namespaces_HeadersUseThePrefixAndAttributesWithoutOneStayPlain()
    {
        // Arrange
        XElement root = Load("<r xmlns:p=\"urn:p\"><i id=\"1\"><p:name>A</p:name></i><i id=\"2\"/></r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Columns.Select(c => c.Header), Is.EqualTo(L("@id", "p:name")));
    }

    [Test]
    public void Build_MoreRowsThanTheLimit_KeepsTheFirstAndReportsTheTotal()
    {
        // Arrange
        XElement root = Load("<r>" + string.Concat(Enumerable.Repeat("<i x=\"1\"/>", 10)) + "</r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 4);

        // Assert
        Assert.That(data.Rows, Has.Count.EqualTo(4));
        Assert.That(data.TotalRows, Is.EqualTo(10));
    }

    [Test]
    public void Build_NoChildElements_IsEmpty()
    {
        // Arrange
        XElement root = Load("<r>text</r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Rows, Is.Empty);
        Assert.That(data.Columns, Is.Empty);
    }

    [Test]
    public void Row_CarriesItsLineAndColumn()
    {
        // Arrange
        XElement root = Load("<r>\n  <i x=\"1\"/>\n  <i x=\"2\"/>\n</r>");

        // Act
        GridData data = XmlGridBuilder.Build(root, 100);

        // Assert
        Assert.That(data.Rows[1].Line, Is.EqualTo(3));
        Assert.That(data.Rows[1].Column, Is.EqualTo(4));
    }
}
