FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY api/Foundit.Api.csproj ./api/
COPY database/lost_found_db.sql ./database/lost_found_db.sql
RUN dotnet restore ./api/Foundit.Api.csproj
COPY api/ ./api/
WORKDIR /src/api
RUN dotnet publish Foundit.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish ./
RUN mkdir -p /app/uploads
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Foundit.Api.dll"]
