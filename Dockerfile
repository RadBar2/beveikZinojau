# Stage 1: Build & publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY beveikZinojau.lt/*.csproj beveikZinojau.lt/
COPY beveikZinojau.lt/beveikZinojau.lt.ServiceDefaults/*.csproj beveikZinojau.lt/beveikZinojau.lt.ServiceDefaults/
RUN dotnet restore beveikZinojau.lt/beveikZinojau.lt.csproj

COPY beveikZinojau.lt/ beveikZinojau.lt/
# Matches CI fallback if appsettings.json isn't committed
RUN cp -n beveikZinojau.lt/appsettings.example.json beveikZinojau.lt/appsettings.json || true

RUN dotnet publish beveikZinojau.lt/beveikZinojau.lt.csproj -c Release -o /app/publish --no-restore

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "beveikZinojau.lt.dll"]