using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class LineMapperTests
{
    // Each case: old text, new text, the breakpoint line (1-based), and where it ends up (0 = removed).
    [TestCase("a\nb\nc\nd", "a\nb\nX\nc\nd", 3, 4, TestName = "InsertLineAtTheBreakpointLine_ItMovesDown")]
    [TestCase("a\nb\nc\nd", "a\nX\nb\nc\nd", 3, 4, TestName = "InsertLineAbove_ItMovesDown")]
    [TestCase("a\nb\nc\nd", "a\nb\nc\nX\nd", 3, 3, TestName = "InsertLineBelow_ItStays")]
    [TestCase("a\nb\nc\nd", "a\nb\nc\nd\nX", 3, 3, TestName = "AppendLineAtTheEnd_ItStays")]
    [TestCase("a\nb\nc\nd", "X\na\nb\nc\nd", 3, 4, TestName = "InsertAtTheStart_ItMovesDown")]
    [TestCase("a\nb\nc\nd", "a\nc\nd", 3, 2, TestName = "DeleteLineAbove_ItMovesUp")]
    [TestCase("a\nb\nc\nd", "a\nb\nd", 3, 0, TestName = "DeleteTheBreakpointLine_ItIsRemoved")]
    [TestCase("a\nb\nc\nd", "a\nb\nc", 3, 3, TestName = "DeleteLineBelow_ItStays")]
    [TestCase("a\nb\nc\nd", "d", 3, 0, TestName = "DeleteSeveralLinesIncludingIt_ItIsRemoved")]
    [TestCase("a\nb\nc\nd", "a\nb\nc\nd", 3, 3, TestName = "NoChange_ItStays")]
    [TestCase("a\nb\nc\nd", "a\nb\ncXYZ\nd", 3, 3, TestName = "TypeInsideTheLine_ItStays")]
    [TestCase("a\nb\nc\nd", "a\nb\n\nd", 3, 3, TestName = "ClearTheLinesText_ItStays")]
    [TestCase("a\nb\ncde\nd", "a\nb\nc\nde\nd", 3, 3, TestName = "EnterInTheMiddleOfTheLine_ItStaysOnTheFirstHalf")]
    [TestCase("a\nb\ncde\nd", "a\nb\n\ncde\nd", 3, 4, TestName = "EnterAtTheStartOfTheLine_ItMovesWithItsCode")]
    [TestCase("a\nb\ncde\nd", "a\nb\ncde\n\nd", 3, 3, TestName = "EnterAtTheEndOfTheLine_ItStays")]
    [TestCase("a\nb\nc\nd", "a\nbc\nd", 3, 0, TestName = "JoinTheBreakpointLineToTheOneAbove_ItIsRemoved")]
    [TestCase("a\nb\nc\nd", "a\nb\ncd", 3, 3, TestName = "JoinTheLineBelowIntoIt_ItStaysOnTheFirstLine")]
    [TestCase("a\nb\nc\nd", "a\nb\ncd", 4, 0, TestName = "JoinTheLineBelowIntoIt_TheLineBelowLosesItsBreakpoint")]
    [TestCase("a\r\nb\r\nc\r\nd", "a\r\nX\r\nb\r\nc\r\nd", 3, 4, TestName = "CrLfInsertLineAbove_ItMovesDown")]
    [TestCase("a\r\nb\r\nc\r\nd", "a\r\nc\r\nd", 3, 2, TestName = "CrLfDeleteLineAbove_ItMovesUp")]
    [TestCase("a\nb\nc\nd", "", 3, 0, TestName = "EverythingDeleted_ItIsRemoved")]
    [TestCase("", "a\nb", 1, 1, TestName = "TypeIntoAnEmptyText_LineOneStays")]
    [TestCase("a\nb\nc\nd\ne", "a\nB1\nB2\nB3\ne", 4, 4, TestName = "ReplaceThreeLinesWithThree_ItStays")]
    [TestCase("a\nb\nc\nd\ne", "a\nB1\ne", 4, 0, TestName = "ReplaceThreeLinesWithOne_TheThirdIsRemoved")]
    [TestCase("a\nb\nc\nd\ne", "a\nB1\ne", 5, 3, TestName = "ReplaceThreeLinesWithOne_LinesBelowMoveUp")]
    [TestCase("a\nb\nc\nd\ne", "a\nB1\nB2\nB3\nB4\nB5\ne", 5, 7, TestName = "ReplaceThreeLinesWithFive_LinesBelowMoveDown")]
    public void Map_Edit_PutsTheBreakpointWhereItsLineWent(string oldText, string newText, int line, int expected)
    {
        // Arrange
        int[] lines = { line };

        // Act
        Dictionary<int, int> map = LineMapper.Map(oldText, newText, lines);

        // Assert
        Assert.That(map.TryGetValue(line, out int actual) ? actual : 0, Is.EqualTo(expected));
    }

    [Test]
    public void Map_SeveralBreakpoints_AreMappedTogether()
    {
        // Arrange
        int[] lines = { 1, 3, 5 };

        // Act
        Dictionary<int, int> map = LineMapper.Map("a\nb\nc\nd\ne", "a\nX\nY\nb\nc\nd\ne", lines);

        // Assert
        Assert.That(map.OrderBy(m => m.Key).Select(m => m.Key + ">" + m.Value), Is.EqualTo(s_expected));
    }

    private static readonly string[] s_expected = { "1>1", "3>5", "5>7" };
}
