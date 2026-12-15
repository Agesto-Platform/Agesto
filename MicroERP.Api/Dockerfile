# Imagem da API do Agesto: Render (render.yaml, Linux x64) e VM da Oracle (DEC-64, ARM ou x64).
# O SDK roda na arquitetura de quem compila e gera o código para a arquitetura da
# imagem (TARGETARCH, preenchido pelo BuildKit): amd64 -> linux-x64, arm64 -> linux-arm64.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY MicroERP.Api.csproj ./
# O restore precisa saber do ReadyToRun para baixar o compilador (Crossgen2); sem isso,
# o publish com --no-restore falha com NETSDK1094 (deploy de 10/12/2026).
RUN RID=$([ "$TARGETARCH" = "arm64" ] && echo linux-arm64 || echo linux-x64) \
    && dotnet restore -r "$RID" -p:PublishReadyToRun=true
COPY . ./
# ReadyToRun (KAN-116): o código já sai compilado para a arquitetura e a API sobe e aquece
# mais rápido com 0,1 CPU (teste de 10/12/2026: /health em ~11 s em vez de ~16 s).
RUN RID=$([ "$TARGETARCH" = "arm64" ] && echo linux-arm64 || echo linux-x64) \
    && dotnet publish -c Release -r "$RID" --self-contained false -p:PublishReadyToRun=true -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Imagem aspnet do .NET 10 já roda como usuário não-root "app".
USER app
ENTRYPOINT ["dotnet", "MicroERP.Api.dll"]
