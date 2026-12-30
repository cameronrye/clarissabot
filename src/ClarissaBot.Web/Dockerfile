# Build stage
FROM node:22-alpine AS build
WORKDIR /app

# Install dependencies
COPY package.json package-lock.json ./
RUN npm ci

# Build the app
COPY . .
RUN npm run build

# Runtime stage with nginx
FROM nginx:alpine AS runtime

# Run as the unprivileged nginx user, with everything writable in /tmp and conf.d
RUN sed -i 's|^pid .*|pid /tmp/nginx.pid;|; s|^user .*||' /etc/nginx/nginx.conf \
    && sed -i 's|^http {|http {\n    client_body_temp_path /tmp/client_temp;\n    proxy_temp_path /tmp/proxy_temp;\n    fastcgi_temp_path /tmp/fastcgi_temp;\n    uwsgi_temp_path /tmp/uwsgi_temp;\n    scgi_temp_path /tmp/scgi_temp;|' /etc/nginx/nginx.conf \
    && rm /etc/nginx/conf.d/default.conf \
    && chown nginx:nginx /etc/nginx/conf.d

COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html

# API_URL is where the API listens; API_KEY must match the API's API_KEY
ENV API_URL=http://127.0.0.1:5080 \
    API_KEY="" \
    NGINX_ENVSUBST_FILTER="^API_"

USER nginx
EXPOSE 8080
