FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/swe-1.csproj backend/
RUN dotnet restore backend/swe-1.csproj
COPY backend/ backend/
RUN dotnet publish backend/swe-1.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
ENV Database__Path=/app/data/swe-1.db
COPY --from=build /app/publish .
RUN mkdir -p /app/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "swe-1.dll"]