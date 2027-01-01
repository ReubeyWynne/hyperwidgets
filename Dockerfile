FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Hyper.Shared.props Hyper.AdjacentCss.targets ./
COPY Hyper/ Hyper/
COPY Hyper.Generators/ Hyper.Generators/
COPY Hyper.UI/ Hyper.UI/
COPY docs/ docs/
COPY assets/ assets/
COPY samples/Clockwork/ samples/Clockwork/
COPY samples/DropHouse/ samples/DropHouse/
COPY samples/HyperRail/ samples/HyperRail/
COPY samples/Shared/ samples/Shared/
COPY samples/Site/ samples/Site/
RUN dotnet publish samples/Site/Site.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Site.dll"]
