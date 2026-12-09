FROM nginx:1.27-alpine
RUN apk add --no-cache gettext
COPY nginx.conf /etc/nginx/templates/default.conf.template
COPY docker-entrypoint.sh /usr/local/bin/foundit-entrypoint
RUN chmod +x /usr/local/bin/foundit-entrypoint
COPY index.html styles.css ui.js account.js app.js /usr/share/nginx/html/
COPY assets/ /usr/share/nginx/html/assets/
ENV API_UPSTREAM=api:8080
EXPOSE 80
ENTRYPOINT ["/usr/local/bin/foundit-entrypoint"]
CMD ["nginx", "-g", "daemon off;"]
