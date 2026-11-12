FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props StudentAdvisory.slnx ./
# Önce yalnızca proje ve kilit dosyaları kopyalanır: kod değişse de paket katmanı önbellekten gelir
COPY src/StudentAdvisory.Domain/*.csproj src/StudentAdvisory.Domain/packages.lock.json src/StudentAdvisory.Domain/
COPY src/StudentAdvisory.Application/*.csproj src/StudentAdvisory.Application/packages.lock.json src/StudentAdvisory.Application/
COPY src/StudentAdvisory.Infrastructure/*.csproj src/StudentAdvisory.Infrastructure/packages.lock.json src/StudentAdvisory.Infrastructure/
COPY src/StudentAdvisory.Api/*.csproj src/StudentAdvisory.Api/packages.lock.json src/StudentAdvisory.Api/
RUN dotnet restore src/StudentAdvisory.Api/StudentAdvisory.Api.csproj --locked-mode
COPY src/ src/
RUN dotnet publish src/StudentAdvisory.Api/StudentAdvisory.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
# Root olmayan kullanıcıyla çalış (imajda hazır gelen "app" kullanıcısı)
USER app
ENTRYPOINT ["dotnet", "StudentAdvisory.Api.dll"]
