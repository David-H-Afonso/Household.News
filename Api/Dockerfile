FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Household.News.csproj ./
RUN dotnet restore
COPY *.cs sources.json ./
RUN dotnet publish --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
LABEL org.opencontainers.image.source="https://github.com/David-H-Afonso/Household.News" \
      org.opencontainers.image.description="RSS and Steam collector and reading state API for Household News"
WORKDIR /app
COPY --from=build /out ./
RUN mkdir -p /data && chown "$APP_UID:$APP_UID" /data
ENV ASPNETCORE_HTTP_PORTS=8080 News__DatabasePath=/data/news.db
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s CMD ["dotnet", "Household.News.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "Household.News.dll"]
