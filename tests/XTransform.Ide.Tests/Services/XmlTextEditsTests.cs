using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class XmlTextEditsTests
{
    private static XDocument Parse(string text) => XDocument.Parse(text, LoadOptions.SetLineInfo);

    private static string WithEnding(string text, string ending) => text.Replace("\n", ending, System.StringComparison.Ordinal);

    // Applies an edit to the first element named "i" (or its attribute) and returns the new text.
    private static string SetAttr(string text, string value, string attribute = "id")
    {
        XAttribute target = Parse(text).Descendants("i").First().Attribute(attribute)!;
        TextEdit? edit = XmlTextEdits.SetAttributeValue(text, target, value);
        Assert.That(edit, Is.Not.Null);
        return XmlTextEdits.Apply(text, edit!.Value);
    }

    private static string AddAttr(string text, string name, string value)
    {
        TextEdit? edit = XmlTextEdits.AddAttribute(text, Parse(text).Descendants("i").First(), name, value);
        Assert.That(edit, Is.Not.Null);
        return XmlTextEdits.Apply(text, edit!.Value);
    }

    private static string SetText(string text, string value, string element = "n")
    {
        TextEdit? edit = XmlTextEdits.SetElementText(text, Parse(text).Descendants(element).Last(), value);
        Assert.That(edit, Is.Not.Null);
        return XmlTextEdits.Apply(text, edit!.Value);
    }

    private static string AddChild(string text, string name, string value)
    {
        TextEdit? edit = XmlTextEdits.AddChildElement(text, Parse(text).Descendants("i").First(), name, value);
        Assert.That(edit, Is.Not.Null);
        return XmlTextEdits.Apply(text, edit!.Value);
    }

    // ── Position to offset ────────────────────────────────────────────────────

    [TestCase("ab\ncd", 2, 2, 4)]
    [TestCase("ab\r\ncd", 2, 2, 5)]
    [TestCase("ab\rcd", 2, 2, 4)]
    [TestCase("ab\r\n\r\ncd", 3, 1, 6)]
    [TestCase("ab", 1, 3, 2)]
    [TestCase("ab", 2, 1, -1)]
    [TestCase("ab", 0, 1, -1)]
    public void OffsetOf_LineAndColumn_ReturnsTheOffset(string text, int line, int column, int expected)
    {
        // Arrange / Act
        int offset = XmlTextEdits.OffsetOf(text, line, column);

        // Assert
        Assert.That(offset, Is.EqualTo(expected));
    }

    // ── Attributes ────────────────────────────────────────────────────────────

    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\r")]
    public void SetAttributeValue_AnyLineEnding_ChangesOnlyTheValue(string ending)
    {
        // Arrange
        string text = WithEnding("<a>\n  <!-- keep -->\n  <i id=\"1\" x=\"2\"/>\n</a>", ending);

        // Act
        string result = SetAttr(text, "9");

        // Assert
        Assert.That(result, Is.EqualTo(WithEnding("<a>\n  <!-- keep -->\n  <i id=\"9\" x=\"2\"/>\n</a>", ending)));
    }

    [Test]
    public void SetAttributeValue_SingleQuotesAndSpacesAroundEquals_KeepsThem()
    {
        // Arrange / Act
        string result = SetAttr("<a><i id = 'it'/></a>", "it's");

        // Assert
        Assert.That(result, Is.EqualTo("<a><i id = 'it&apos;s'/></a>"));
    }

    [Test]
    public void SetAttributeValue_SpecialCharacters_AreEscapedAndRoundTrip()
    {
        // Arrange
        const string value = "a & b < \"c\"\nd\te";

        // Act
        string result = SetAttr("<a><i id=\"1\"/></a>", value);

        // Assert
        Assert.That(Parse(result).Descendants("i").First().Attribute("id")!.Value, Is.EqualTo(value));
        Assert.That(result, Does.Contain("&amp;").And.Contain("&lt;").And.Contain("&quot;").And.Contain("&#10;").And.Contain("&#9;"));
    }

    [Test]
    public void SetAttributeValue_EarlierAttributeHoldsAGreaterThan_FindsTheRightValue()
    {
        // Arrange / Act
        string result = SetAttr("<a><i x=\"1>2\" id=\"1\"/></a>", "7");

        // Assert
        Assert.That(result, Is.EqualTo("<a><i x=\"1>2\" id=\"7\"/></a>"));
    }

    [Test]
    public void SetAttributeValue_PrefixedAttribute_FindsItByLocalName()
    {
        // Arrange
        string text = "<a xmlns:p=\"urn:p\"><i p:id=\"1\"/></a>";
        XAttribute target = Parse(text).Descendants("i").First().Attribute(XName.Get("id", "urn:p"))!;

        // Act
        TextEdit? edit = XmlTextEdits.SetAttributeValue(text, target, "2");

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a xmlns:p=\"urn:p\"><i p:id=\"2\"/></a>"));
    }

    [Test]
    public void SetAttributeValue_TextEditedSinceParsing_ReturnsNull()
    {
        // Arrange
        string text = "<a><i id=\"1\"/></a>";
        XAttribute target = Parse(text).Descendants("i").First().Attribute("id")!;

        // Act
        TextEdit? edit = XmlTextEdits.SetAttributeValue("<a><zzzz id=\"1\"/></a>", target, "2");

        // Assert
        Assert.That(edit, Is.Null);
    }

    [TestCase("<a><i id=\"1\"/></a>", "<a><i id=\"1\" b=\"v\"/></a>")]
    [TestCase("<a><i id=\"1\" /></a>", "<a><i id=\"1\" b=\"v\" /></a>")]
    [TestCase("<a><i>x</i></a>", "<a><i b=\"v\">x</i></a>")]
    [TestCase("<a><i x=\">\"></i></a>", "<a><i x=\">\" b=\"v\"></i></a>")]
    [TestCase("<a><i/></a>", "<a><i b=\"v\"/></a>")]
    public void AddAttribute_StartTag_InsertsAfterTheLastAttribute(string text, string expected)
    {
        // Arrange / Act
        string result = AddAttr(text, "b", "v");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    // ── Element text ──────────────────────────────────────────────────────────

    [TestCase("<a><n>A</n></a>", "<a><n>Z</n></a>")]
    [TestCase("<a><n/></a>", "<a><n>Z</n></a>")]
    [TestCase("<a><n /></a>", "<a><n>Z</n></a>")]
    [TestCase("<a><n k=\"1\"/></a>", "<a><n k=\"1\">Z</n></a>")]
    [TestCase("<a><n k=\"1\" /></a>", "<a><n k=\"1\">Z</n></a>")]
    [TestCase("<a><n></n></a>", "<a><n>Z</n></a>")]
    [TestCase("<a><n>x &amp; y</n></a>", "<a><n>Z</n></a>")]
    [TestCase("<a>\n  <n>one</n>\n  <n>two</n>\n</a>", "<a>\n  <n>one</n>\n  <n>Z</n>\n</a>")]
    public void SetElementText_PlainTextOrEmpty_ReplacesJustTheContent(string text, string expected)
    {
        // Arrange / Act
        string result = SetText(text, "Z");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void SetElementText_SpecialCharacters_AreEscapedAndRoundTrip()
    {
        // Arrange
        const string value = "1 < 2 && 3 > 2 ]]> done";

        // Act
        string result = SetText("<a><n>x</n></a>", value);

        // Assert
        Assert.That(Parse(result).Descendants("n").Single().Value, Is.EqualTo(value));
    }

    [TestCase("<a><n>a<!--c-->b</n></a>")]
    [TestCase("<a><n><![CDATA[x]]></n></a>")]
    [TestCase("<a><n>a<b/></n></a>")]
    [TestCase("<a><n>a<?pi x?></n></a>")]
    public void SetElementText_ContentIsNotPlainText_ReturnsNull(string text)
    {
        // Arrange
        XElement target = Parse(text).Descendants("n").First();

        // Act
        TextEdit? edit = XmlTextEdits.SetElementText(text, target, "Z");

        // Assert
        Assert.That(edit, Is.Null);
    }

    [Test]
    public void SetElementText_NestedElementsOfTheSameName_UsesTheRightEndTag()
    {
        // Arrange
        string text = "<a><n><n>in</n></n><n>out</n></a>";
        XElement target = Parse(text).Root!.Elements("n").Last();

        // Act
        TextEdit? edit = XmlTextEdits.SetElementText(text, target, "Z");

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a><n><n>in</n></n><n>Z</n></a>"));
    }

    [Test]
    public void SetElementText_PrefixedElement_KeepsThePrefixWhenExpandingAnEmptyOne()
    {
        // Arrange
        string text = "<a xmlns:p=\"urn:p\"><p:n/></a>";
        XElement target = Parse(text).Root!.Elements().First();

        // Act
        TextEdit? edit = XmlTextEdits.SetElementText(text, target, "Z");

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a xmlns:p=\"urn:p\"><p:n>Z</p:n></a>"));
    }

    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\r")]
    public void SetElementText_AnyLineEnding_FindsTheElement(string ending)
    {
        // Arrange
        string text = WithEnding("<a>\n  <i>\n    <n>old</n>\n  </i>\n</a>", ending);

        // Act
        string result = SetText(text, "new");

        // Assert
        Assert.That(result, Is.EqualTo(WithEnding("<a>\n  <i>\n    <n>new</n>\n  </i>\n</a>", ending)));
    }

    // ── Whole elements ────────────────────────────────────────────────────────

    private static XElement Item(string text, int index) => Parse(text).Root!.Elements("i").ElementAt(index);

    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\r")]
    public void DeleteElement_OnItsOwnLines_RemovesTheLinesToo(string ending)
    {
        // Arrange
        string text = WithEnding("<a>\n  <i id=\"1\"/>\n  <i id=\"2\"><x>y</x></i>\n  <i id=\"3\"/>\n</a>", ending);

        // Act
        TextEdit? edit = XmlTextEdits.DeleteElement(text, Item(text, 1));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo(WithEnding("<a>\n  <i id=\"1\"/>\n  <i id=\"3\"/>\n</a>", ending)));
    }

    [Test]
    public void DeleteElement_MultiLineElement_RemovesAllItsLines()
    {
        // Arrange
        string text = "<a>\n  <i id=\"1\">\n    <x/>\n  </i>\n  <i id=\"2\"/>\n</a>";

        // Act
        TextEdit? edit = XmlTextEdits.DeleteElement(text, Item(text, 0));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a>\n  <i id=\"2\"/>\n</a>"));
    }

    [Test]
    public void DeleteElement_SharingALineWithOthers_RemovesOnlyTheElement()
    {
        // Arrange
        string text = "<a><i id=\"1\"/><i id=\"2\"/></a>";

        // Act
        TextEdit? edit = XmlTextEdits.DeleteElement(text, Item(text, 0));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a><i id=\"2\"/></a>"));
    }

    [Test]
    public void DeleteElement_FollowedByTheEndTagOnItsLine_RemovesOnlyTheElement()
    {
        // Arrange
        string text = "<a>\n  <i id=\"1\"/></a>";

        // Act
        TextEdit? edit = XmlTextEdits.DeleteElement(text, Item(text, 0));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a>\n  </a>"));
    }

    [TestCase("\n")]
    [TestCase("\r\n")]
    public void DuplicateElement_OnItsOwnLines_AddsACopyBelowWithTheSameIndent(string ending)
    {
        // Arrange
        string text = WithEnding("<a>\n  <i id=\"1\"><x>y</x></i>\n  <i id=\"2\"/>\n</a>", ending);

        // Act
        TextEdit? edit = XmlTextEdits.DuplicateElement(text, Item(text, 0));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo(WithEnding("<a>\n  <i id=\"1\"><x>y</x></i>\n  <i id=\"1\"><x>y</x></i>\n  <i id=\"2\"/>\n</a>", ending)));
    }

    [Test]
    public void DuplicateElement_MultiLineElement_CopiesAllOfIt()
    {
        // Arrange
        string text = "<a>\n  <i>\n    <x/>\n  </i>\n</a>";

        // Act
        TextEdit? edit = XmlTextEdits.DuplicateElement(text, Item(text, 0));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a>\n  <i>\n    <x/>\n  </i>\n  <i>\n    <x/>\n  </i>\n</a>"));
    }

    [Test]
    public void DuplicateElement_Inline_AddsTheCopyRightAfter()
    {
        // Arrange
        string text = "<a><i id=\"1\"/><i id=\"2\"/></a>";

        // Act
        TextEdit? edit = XmlTextEdits.DuplicateElement(text, Item(text, 0));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a><i id=\"1\"/><i id=\"1\"/><i id=\"2\"/></a>"));
    }

    [Test]
    public void DuplicateElement_LastLineWithNoBreakAfterIt_StartsANewLine()
    {
        // Arrange
        string text = "<a>\n  <i id=\"1\"/>";
        XElement item = XDocument.Parse(text + "</a>", LoadOptions.SetLineInfo).Root!.Element("i")!;

        // Act
        TextEdit? edit = XmlTextEdits.DuplicateElement(text + "</a>", item);

        // Assert: the element shares its line with the end tag, so it is copied inline.
        Assert.That(XmlTextEdits.Apply(text + "</a>", edit!.Value), Is.EqualTo("<a>\n  <i id=\"1\"/><i id=\"1\"/></a>"));
    }

    [Test]
    public void AddEmptySiblingAfter_OnItsOwnLine_AddsAnEmptyElementOfTheSameName()
    {
        // Arrange
        string text = "<a xmlns:p=\"urn:p\">\n  <p:i id=\"1\">x</p:i>\n</a>";
        XElement item = Parse(text).Root!.Elements().First();

        // Act
        TextEdit? edit = XmlTextEdits.AddEmptySiblingAfter(text, item);

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a xmlns:p=\"urn:p\">\n  <p:i id=\"1\">x</p:i>\n  <p:i/>\n</a>"));
    }

    [Test]
    public void SwapElements_AdjacentRows_ExchangesThemKeepingTheIndent()
    {
        // Arrange
        string text = "<a>\n  <i id=\"1\"/>\n  <i id=\"2\"><x/></i>\n</a>";

        // Act
        TextEdit? edit = XmlTextEdits.SwapElements(text, Item(text, 0), Item(text, 1));

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a>\n  <i id=\"2\"><x/></i>\n  <i id=\"1\"/>\n</a>"));
    }

    [Test]
    public void SwapElements_WithOtherContentBetween_LeavesThatContentWhereItWas()
    {
        // Arrange
        string text = "<a>\n  <i id=\"1\"/>\n  <!-- note -->\n  <j/>\n  <i id=\"2\"/>\n</a>";
        XElement root = Parse(text).Root!;

        // Act
        TextEdit? edit = XmlTextEdits.SwapElements(text, root.Elements("i").First(), root.Elements("i").Last());

        // Assert
        Assert.That(XmlTextEdits.Apply(text, edit!.Value), Is.EqualTo("<a>\n  <i id=\"2\"/>\n  <!-- note -->\n  <j/>\n  <i id=\"1\"/>\n</a>"));
    }

    [Test]
    public void SwapElements_GivenInTheWrongOrder_ReturnsNull()
    {
        // Arrange
        string text = "<a><i id=\"1\"/><i id=\"2\"/></a>";

        // Act
        TextEdit? edit = XmlTextEdits.SwapElements(text, Item(text, 1), Item(text, 0));

        // Assert
        Assert.That(edit, Is.Null);
    }

    [Test]
    public void DeleteElement_TextEditedSinceParsing_ReturnsNull()
    {
        // Arrange
        string text = "<a><i id=\"1\"/></a>";
        XElement item = Item(text, 0);

        // Act
        TextEdit? edit = XmlTextEdits.DeleteElement("<a><zzzz id=\"1\"/></a>", item);

        // Assert
        Assert.That(edit, Is.Null);
    }

    // ── Adding a child ────────────────────────────────────────────────────────

    [TestCase("\n")]
    [TestCase("\r\n")]
    public void AddChildElement_LastChildOnItsOwnLine_AddsALineWithTheSameIndent(string ending)
    {
        // Arrange
        string text = WithEnding("<a>\n  <i>\n    <x>1</x>\n  </i>\n</a>", ending);

        // Act
        string result = AddChild(text, "y", "2");

        // Assert
        Assert.That(result, Is.EqualTo(WithEnding("<a>\n  <i>\n    <x>1</x>\n    <y>2</y>\n  </i>\n</a>", ending)));
    }

    [TestCase("<a><i><x>1</x></i></a>", "<a><i><x>1</x><y>2</y></i></a>")]
    [TestCase("<a><i/></a>", "<a><i><y>2</y></i></a>")]
    [TestCase("<a><i /></a>", "<a><i><y>2</y></i></a>")]
    [TestCase("<a><i id=\"1\"></i></a>", "<a><i id=\"1\"><y>2</y></i></a>")]
    [TestCase("<a><i><x>1</x><!--c--></i></a>", "<a><i><x>1</x><!--c--><y>2</y></i></a>")]
    public void AddChildElement_VariousShapes_InsertsTheChildAtTheEnd(string text, string expected)
    {
        // Arrange / Act
        string result = AddChild(text, "y", "2");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
        Assert.That(Parse(result).Descendants("y").Count(), Is.EqualTo(1));
    }

    [Test]
    public void AddChildElement_SpecialCharacters_AreEscaped()
    {
        // Arrange / Act
        string result = AddChild("<a><i><x>1</x></i></a>", "y", "a<b&c");

        // Assert
        Assert.That(Parse(result).Descendants("y").Single().Value, Is.EqualTo("a<b&c"));
    }
}
