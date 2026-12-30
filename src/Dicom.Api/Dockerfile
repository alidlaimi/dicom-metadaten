# Build from the root of the repository: docker build -f src/Dicom.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /repo
COPY global.json ./
COPY src/ src/
RUN dotnet publish src/Dicom.Api --configuration Release --output /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app ./
# The base image contains this user without root rights.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Dicom.Api.dll"]
