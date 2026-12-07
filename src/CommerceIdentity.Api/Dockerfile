FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CommerceIdentity.Api/CommerceIdentity.Api.csproj src/CommerceIdentity.Api/
RUN dotnet restore src/CommerceIdentity.Api/CommerceIdentity.Api.csproj
COPY src/CommerceIdentity.Api/ src/CommerceIdentity.Api/
RUN dotnet publish src/CommerceIdentity.Api/CommerceIdentity.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "CommerceIdentity.Api.dll"]
