using Hyper;
using Microsoft.AspNetCore.Http;

namespace ConsumerFixtures;

[Route("GET /people/{PersonId}")]
public sealed partial record RouteBinding(int Id)
{
    public static IResult Handle(RouteBinding route) => Results.Ok(route.Id);
}
