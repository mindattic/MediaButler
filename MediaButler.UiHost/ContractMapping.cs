namespace MediaButler.UiHost;

/// <summary>
/// Between the desktop action catalog and the generated contract types. The two <c>PipelineAction</c> enums have the
/// same names but not the same type, so they are matched by name.
/// </summary>
internal static class ContractMapping
{
    public static Desktop.PipelineAction ToDesktop(this Contract.PipelineAction action) =>
        Enum.Parse<Desktop.PipelineAction>(action.ToString());

    public static Contract.PipelineAction ToContract(this Desktop.PipelineAction action) =>
        Enum.Parse<Contract.PipelineAction>(action.ToString());

    public static Contract.ActionInfo ToContract(this Desktop.ActionInfo info) => new(
        info.Action.ToContract(),
        info.ButtonLabel,
        info.Tooltip,
        info.LogLabel,
        info.ShowsMode,
        info.PrintsReport,
        info.LiveConfirmation is { } live
            ? new Contract.LiveConfirmation(live.Title, live.Message, live.AcceptText, live.CancelText)
            : null,
        info.FolderPrompt is { } prompt
            ? new Contract.FolderPrompt(prompt.Title, prompt.Message, prompt.MaxLength, prompt.StartsWithSourcePath)
            : null,
        info.Choice is { } choice
            ? new Contract.ActionChoice(
                choice.Title,
                choice.CancelText,
                [.. choice.Options.Select(option => new Contract.ActionOption(option.Label, option.Action.ToContract()))])
            : null);
}
