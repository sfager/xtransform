using System;
using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>Where the time of a run went for one template or function.</summary>
/// <param name="Name">What to show: the name, or the match pattern for a template without one.</param>
/// <param name="IsFunction">True for an <c>xsl:function</c>, false for an <c>xsl:template</c>.</param>
/// <param name="ModuleUri">The stylesheet module it is declared in; <see langword="null"/> for the principal stylesheet text.</param>
/// <param name="Line">The 1-based line of its declaration; 0 when unknown.</param>
/// <param name="Column">The 1-based column; 0 when unknown.</param>
/// <param name="Calls">How many times it was entered.</param>
/// <param name="Total">Time from entering to leaving, including what it called; a recursive call inside itself is not counted twice.</param>
/// <param name="Self">Time spent in its own body, without the templates and functions it called.</param>
internal sealed record ProfileEntry(string Name, bool IsFunction, string? ModuleUri, int Line, int Column, int Calls, TimeSpan Total, TimeSpan Self);

/// <summary>The profile of one run: one entry per template or function that was entered.</summary>
/// <param name="Entries">The entries, in no particular order.</param>
internal sealed record ProfileReport(IReadOnlyList<ProfileEntry> Entries);
