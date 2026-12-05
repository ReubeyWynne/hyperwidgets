FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY Hyper/ Hyper/
COPY Hyper.Generators/ Hyper.Generators/
COPY Hyper.UI/ Hyper.UI/
COPY samples/Demo/ samples/Demo/
RUN dotnet publish samples/Demo/Demo.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Demo.dll"]
