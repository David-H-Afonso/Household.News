FROM nginxinc/nginx-unprivileged:stable-alpine
LABEL org.opencontainers.image.source="https://github.com/David-H-Afonso/Household.News" \
      org.opencontainers.image.description="Editorial reader and same-origin proxy for Household News"
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY index.html reader.js styles.css /usr/share/nginx/html/
COPY assets/ /usr/share/nginx/html/assets/
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s CMD wget -q -O /dev/null http://127.0.0.1:8080/healthz || exit 1
