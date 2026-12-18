namespace Site.Pages;

/// <summary>
/// A team list with an invite dialog. Every page load makes a team of its own, so visitors never see each other's changes.
/// </summary>
[Region("/regions/team/{Id}")]
public sealed partial record TeamRegion(string Id) : Region
{
    private static readonly Signal<string> Name = new("teamInviteName");
    private static readonly Signal<string> Email = new("teamInviteEmail");
    private static readonly Signal<string> Role = new("teamInviteRole");

    private static readonly ChoiceOption[] Roles = [new("Editor", "Editor"), new("Viewer", "Viewer")];

    private Key InviteDialog => $"team-{Id}-invite";
    private Key FormKey => $"team-{Id}-invite-form";
    private Key ListKey => $"team-{Id}-list";
    private Key SeatsKey => $"team-{Id}-seats";
    private Key PaneKey => $"team-{Id}-wire";
    private Key RowKey(int memberId) => $"team-{Id}-member-{memberId}";

    protected override Widget Placeholder() => Text("Loading the team...", style: TextStyle.Muted);

    [Load]
    public Widget Load(TeamStore store) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 16, children: [
            Content(store.All(Id)),
            Wire.Idle(PaneKey, "Invite someone or remove a member. The HTML that the server sends for the action appears here."),
        ]);

    // excerpt: invite
    [Command("POST /invite")]
    public async Task<Patch> Invite(Signals signals, TeamStore store, IServiceProvider services)
    {
        var name = (signals.Get(Name) ?? "").Trim();
        var email = (signals.Get(Email) ?? "").Trim();
        var role = signals.Get(Role) == "Viewer" ? "Viewer" : "Editor";

        var nameError = name.Length is 0 or > 60 ? "Enter a name of up to 60 characters." : null;
        var emailError = !email.Contains('@') || email.Length > 120 ? "Enter an email address such as ada@example.com."
            : store.HasEmail(Id, email) ? "Someone on this team already has that address."
            : null;
        if (nameError is not null || emailError is not null)
            return await Wire.Echo(Patch.Widgets(InviteForm(nameError, emailError)), PaneKey, services, "The form came back with its errors.");

        if (store.Add(Id, name, email, role) is not { } member)
            return await Wire.Echo(Patch.Widgets(InviteForm(formError: $"This team is full. It has {TeamStore.MaxMembers} seats.")), PaneKey, services, "The team is full.");

        var patch = Patch.Append(ListKey, MemberRow(member))
            + Patch.Widgets(Seats(store.All(Id).Count), InviteSent(member))
            + Patch.Signals(Name, "") + Patch.Signals(Email, "");
        return await Wire.Echo(patch, PaneKey, services, $"{member.Name} joined, so the list gained a row.");
    }
    // end excerpt

    [Command("POST /again")]
    public Patch InviteAnother() => Patch.Widgets(InviteForm());

    // excerpt: remove
    [Command("POST /{memberId}/remove")]
    public async Task<Patch> Remove(int memberId, TeamStore store, IServiceProvider services)
    {
        if (store.All(Id).FirstOrDefault(m => m.Id == memberId) is not { Role: not "Owner" })
            return Patch.None;

        store.Remove(Id, memberId);
        var patch = Patch.Remove(RowKey(memberId)) + Patch.Widgets(Seats(store.All(Id).Count));
        return await Wire.Echo(patch, PaneKey, services, "The row left the list and the seat count changed.");
    }
    // end excerpt

    // excerpt: content
    private Widget Content(IReadOnlyList<TeamMember> members) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            Row(spacing: 12, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Expanded(Seats(members.Count)),
                Button("Invite teammate", command: Command.ShowModal(InviteDialog)),
            ]),
            Column(key: ListKey, tag: SemanticTag.UnorderedList, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 8,
                children: [.. members.Select(MemberRow)]),
            Dialog(InviteDialog, "Invite a teammate", InviteForm()),
        ]).Signals(Name, "", ifMissing: true).Signals(Email, "", ifMissing: true).Signals(Role, "Editor", ifMissing: true);

    private Widget Seats(int used) =>
        Container(key: SeatsKey, child: Tabular($"{used} of {TeamStore.MaxMembers} seats used", style: TextStyle.Muted));

    private Widget MemberRow(TeamMember member)
    {
        var confirm = RowKey(member.Id).Then("confirm");
        return Container(key: RowKey(member.Id), tag: SemanticTag.ListItem, child: Card(
            Row(spacing: 12, crossAxisAlignment: CrossAxisAlignment.Center, children: [
                Expanded(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: 2, children: [
                    Text(member.Name, style: TextStyle.Title),
                    Text($"{member.Email} · {member.Role}", style: TextStyle.Muted),
                ])),
                member.Role == "Owner"
                    ? null
                    : Button("Remove", variant: ButtonVariant.Outline, command: Command.ShowModal(confirm)),
                Dialog(confirm, $"Remove {member.Name}?", Text("They lose access to the team straight away."), actions: [
                    Button("Keep", variant: ButtonVariant.Ghost, command: Command.Close(confirm)),
                    Button("Remove", variant: ButtonVariant.Danger, onPressed: Actions.Remove(member.Id), command: Command.Close(confirm)),
                ]),
            ])));
    }

    private Widget InviteForm(string? nameError = null, string? emailError = null, string? formError = null) =>
        Form(key: FormKey, spacing: Space.Md, onSubmit: Actions.Invite(), children: [
            Field("Name", TextField(Name, required: true, name: "name", autocomplete: "name", invalid: nameError is not null), error: nameError),
            Field("Email", TextField(Email, type: InputType.Email, required: true, name: "email", autocomplete: "email", invalid: emailError is not null),
                hint: "They receive a link that works for seven days.", error: emailError),
            Field("Role", Select(Role, Roles, name: "role")),
            formError is null ? null : Text(formError).Class("ui-hint ui-error"),
            Row(spacing: 8, children: [
                Button("Cancel", variant: ButtonVariant.Ghost, command: Command.Close(InviteDialog)),
                SubmitButton("Send invite"),
            ]),
        ]);

    private Widget InviteSent(TeamMember member) =>
        Column(key: FormKey, crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            StatusDot(Status.Success, $"Invitation sent to {member.Email}"),
            Row(spacing: 8, children: [
                Button("Invite another", onPressed: Actions.InviteAnother(), variant: ButtonVariant.Outline),
                Button("Done", command: Command.Close(InviteDialog)),
            ]),
        ]);
    // end excerpt
}
