# Imagen de la API. Se construye desde la raíz del repo (ver docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/VitaeTech.Api/VitaeTech.Api.csproj src/VitaeTech.Api/
RUN dotnet restore src/VitaeTech.Api/VitaeTech.Api.csproj
COPY src/VitaeTech.Api/ src/VitaeTech.Api/
RUN dotnet publish src/VitaeTech.Api/VitaeTech.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
# Usuario sin privilegios que trae la imagen oficial.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "VitaeTech.Api.dll"]
