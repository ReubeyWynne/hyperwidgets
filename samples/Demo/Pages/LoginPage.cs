namespace Demo.Pages;

/// <summary>
/// A sign-in page that sends no script. It sets <see cref="Page.Scripts"/> to <see cref="PageScripts.None"/>, so its response
/// has no <c>script</c> element and no <c>data-*</c> expression, and Program.cs gives it <c>script-src 'none'</c>.
/// The fields have no signal, so the password stays out of the page's state. A failed sign-in shows its error and keeps
/// the user name, but never the password.
/// </summary>
public sealed record LoginForm(string User = "", string? Error = null) : Page
{
    public override string Title => "Sign in";
    public override PageScripts Scripts => PageScripts.None;
    public override int StatusCode => Error is null ? 200 : 401;

    protected override Widget Scaffold() =>
        Center(ConstrainedBox(maxWidth: 360, child: Card(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 12, children: [
            SectionTitle("Sign in"),
            // The demo's only account is ada, with the password analytical.
            PostForm(new SignIn(), [
                Field("User name", TextField("user", value: User, autocomplete: "username", required: true), controlId: "user"),
                Field("Password", TextField("password", type: InputType.Password, autocomplete: "current-password", required: true), error: Error, controlId: "password"),
                SubmitButton("Sign in"),
            ]),
        ]))));
}

[Route("GET /login", Group = "login")]
public sealed partial record ShowLogin
{
    public static LoginForm Handle(ShowLogin route) => new();
}

/// <summary>Part of the <c>login</c> route group, which Program.cs maps with no layout. Checks the form that <see cref="LoginForm"/> posts. The demo keeps no session, so a good sign-in only redirects home.</summary>
[Route("POST /login", Group = "login")]
public sealed partial record SignIn
{
    public static async Task<IResult> Handle(SignIn route, HttpRequest http)
    {
        var form = await http.ReadFormAsync(http.HttpContext.RequestAborted);
        var user = form["user"].ToString();
        return user == "ada" && form["password"].ToString() == "analytical"
            ? Results.Redirect("/")
            : new LoginForm(user, "That user name and password don't match.");
    }
}
