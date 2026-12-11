# Imagem da API do Agesto, usada pelo Render (render.yaml), que roda em Linux x64.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MicroERP.Api.csproj ./
# O restore precisa saber do ReadyToRun para baixar o compilador (Crossgen2); sem isso,
# o publish com --no-restore falha com NETSDK1094 (deploy de 10/12/2026).
RUN dotnet restore -r linux-x64 -p:PublishReadyToRun=true
COPY . ./
# ReadyToRun (KAN-116): o código já sai compilado para Linux x64 e a API sobe e aquece
# mais rápido com 0,1 CPU (teste de 10/12/2026: /health em ~11 s em vez de ~16 s).
RUN dotnet publish -c Release -r linux-x64 --self-contained false -p:PublishReadyToRun=true -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Imagem aspnet do .NET 10 já roda como usuário não-root "app".
USER app
ENTRYPOINT ["dotnet", "MicroERP.Api.dll"]
