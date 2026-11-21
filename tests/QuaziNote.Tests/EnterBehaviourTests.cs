using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>
/// What the Enter key writes. The plan is plain data so the list rules can be checked without a
/// text box; the editor applies it by removing DeleteBeforeCaret characters and writing Insert.
/// </summary>
public class EnterBehaviourTests
{
    [Fact]
    public void Enter_at_the_end_of_a_line_writes_one_newline()
    {
        Assert.Equal("hello\n", Typed("hello", 5));
    }

    [Fact]
    public void Enter_copies_the_indentation_of_the_line()
    {
        Assert.Equal("    hello\n    ", Typed("    hello", 9));
    }

    [Fact]
    public void Enter_copies_a_tab_indent()
    {
        Assert.Equal("\thello\n\t", Typed("\thello", 6));
    }

    [Fact]
    public void Indentation_is_not_copied_when_auto_indent_is_off()
    {
        Assert.Equal("\n", EnterBehaviour.Plan("    hello", 9, autoIndent: false, continueLists: true).Insert);
    }

    [Fact]
    public void A_bullet_is_repeated_on_the_next_line()
    {
        Assert.Equal("- one\n- ", Typed("- one", 5));
    }

    [Fact]
    public void Star_and_plus_bullets_keep_their_own_marker()
    {
        Assert.Equal("* one\n* ", Typed("* one", 5));
        Assert.Equal("+ one\n+ ", Typed("+ one", 5));
    }

    [Fact]
    public void A_numbered_list_counts_up()
    {
        Assert.Equal("3. one\n4. ", Typed("3. one", 6));
    }

    [Fact]
    public void A_numbered_list_keeps_the_parenthesis_style()
    {
        Assert.Equal("1) one\n2) ", Typed("1) one", 6));
    }

    [Fact]
    public void A_nested_item_repeats_its_indent_and_marker()
    {
        Assert.Equal("  - one\n  - ", Typed("  - one", 7));
    }

    [Fact]
    public void A_task_list_continues_with_an_empty_box()
    {
        Assert.Equal("- [x] done\n- [ ] ", Typed("- [x] done", 10));
        Assert.Equal("- [ ] todo\n- [ ] ", Typed("- [ ] todo", 10));
    }

    [Fact]
    public void Enter_on_an_empty_bullet_removes_the_marker()
    {
        Assert.Equal(string.Empty, Typed("- ", 2));
        Assert.Equal(string.Empty, Typed("    - ", 6));
    }

    [Fact]
    public void Enter_on_an_empty_numbered_item_removes_the_marker()
    {
        Assert.Equal(string.Empty, Typed("12. ", 4));
        Assert.Equal(string.Empty, Typed("- [ ] ", 6));
    }

    [Fact]
    public void A_second_enter_on_an_item_releases_the_list()
    {
        string released = Typed("- one", 5);
        string afterSecondEnter = Typed(released, released.Length);

        Assert.Equal("- one\n", afterSecondEnter);
    }

    [Fact]
    public void Enter_in_the_middle_of_an_item_splits_the_text()
    {
        Assert.Equal("- \none", Typed("- one", 2));
    }

    [Fact]
    public void Notepad_style_does_not_continue_lists()
    {
        Assert.Equal("\n", EnterBehaviour.Plan("- one", 5, autoIndent: true, continueLists: false).Insert);
    }

    [Fact]
    public void The_caret_line_decides_the_marker()
    {
        Assert.Equal("first\n  second\n  ", Typed("first\n  second", 14));
    }

    [Fact]
    public void Blank_and_missing_text_stay_handled()
    {
        Assert.True(EnterBehaviour.Plan(null, 0, autoIndent: true, continueLists: true).Handled);
        Assert.True(EnterBehaviour.Plan(string.Empty, 0, autoIndent: true, continueLists: true).Handled);
        Assert.True(EnterBehaviour.Plan("- ", 2, autoIndent: false, continueLists: true).Handled);
    }

    /// <summary>Apply a plan the way the editor does, and return the text that results.</summary>
    private static string Typed(string text, int caret, bool autoIndent = true, bool lists = true)
    {
        EnterAction action = EnterBehaviour.Plan(text, caret, autoIndent, lists);
        int start = caret - action.DeleteBeforeCaret;

        return text[..start] + action.Insert + text[(start + action.DeleteBeforeCaret)..];
    }
}
