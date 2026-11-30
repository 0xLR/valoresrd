FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/ValoresRD/ src/ValoresRD/
RUN dotnet publish src/ValoresRD -c Release -o /app --nologo

FROM nginxinc/nginx-unprivileged:stable-alpine
COPY --from=build /app/wwwroot /usr/share/nginx/html
EXPOSE 8080
