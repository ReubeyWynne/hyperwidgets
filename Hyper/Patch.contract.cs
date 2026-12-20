using Microsoft.AspNetCore.Http;

namespace Hyper.Contracts;

public static class PatchContracts
{
    public static IResult PatchesAreHttpResults() => Patch.None;
}
