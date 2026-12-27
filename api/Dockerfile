FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY dotnet-tools.json ./
RUN dotnet tool restore
COPY Vire.Api/Vire.Api.csproj Vire.Api/
RUN dotnet restore Vire.Api
COPY Vire.Api/ Vire.Api/
RUN dotnet publish Vire.Api -c Release -o /app --no-restore
RUN dotnet ef migrations bundle --project Vire.Api --configuration Release --output /app/migrate

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Vire.Api.dll"]
