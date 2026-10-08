FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props StudentAdvisory.slnx ./
COPY src/StudentAdvisory.Domain/*.csproj src/StudentAdvisory.Domain/
COPY src/StudentAdvisory.Application/*.csproj src/StudentAdvisory.Application/
COPY src/StudentAdvisory.Infrastructure/*.csproj src/StudentAdvisory.Infrastructure/
COPY src/StudentAdvisory.Api/*.csproj src/StudentAdvisory.Api/
RUN dotnet restore src/StudentAdvisory.Api/StudentAdvisory.Api.csproj
COPY src/ src/
RUN dotnet publish src/StudentAdvisory.Api/StudentAdvisory.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
# Root olmayan kullanıcıyla çalış (imajda hazır gelen "app" kullanıcısı)
USER app
ENTRYPOINT ["dotnet", "StudentAdvisory.Api.dll"]
