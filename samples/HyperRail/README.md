# HyperRail simulates a Manchester timetable in memory.

Run the simulation tests from the repository root with the .NET 11 SDK.

```sh
dotnet test --project tests/HyperRail.Tests/HyperRail.Tests.csproj
```

The library has no package or project dependencies. Its public operations take simulated time and identifiers. The site owns elapsed time, concurrency, caching, rendering and HTTP.

```csharp
using HyperRail;

var railway = new Railway();
railway.Advance(3600);
var train = railway.Read().Trains.First(t => t.CanHold);
var forecast = railway.PreviewHold(train.Stop);
railway.Hold(train.Stop);
railway.Advance(120);
var after = railway.Read();
```

## A second of simulation changes the railway in a fixed order.

The timetable introduces services in both directions with repeatable delays. Each service waits outside the network until its first platform is free. Active services run in admission order.

Each train claims a directed block before entering it. It reserves the next block within braking distance and requests its destination platform on approach. If another train owns the resource, the approaching train brakes and waits. The snapshot identifies the blocking service.

Trains accelerate by one metre per second each second up to 20 m/s. Each station stop lasts at least 30 seconds. Trains wait for the advertised departure time when they arrive early.

## A hold applies to one departure.

A stop identifies a service instance and its call index. A hold adds two minutes to the earliest departure, including when a visitor requests it before arrival. Anyone can release it early. The railway rejects duplicate, expired and terminal requests.

The forecast runs two independent copies of the same state. It compares departures in the next 15 minutes against a copy with the hold, allowing another five minutes for delayed departures. Each service appears once with its largest change. Later interventions can change the result.

## The diagram and timetable are illustrative.

Manchester inspired the routes. The service patterns, entry delays, journey times, track lengths and platform assignments are fictional. The model represents trains as points and treats each direction separately. Four simplified junctions lock conflicting arrivals and departures until the train clears the points. The model omits train lengths and detailed signalling rules.

The site runs one shared railway per process. It starts at eight times normal speed, and the speed buttons on the page pause it or set it to 1, 4, 8 or 16 times for every viewer. It advances when a request reads or changes the railway, with catch-up capped at one simulated hour. Restarting the site resets the timetable.
