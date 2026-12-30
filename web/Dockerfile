FROM node:22.24.0-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Only the bundle. The type check runs in the CI, because the tests also need files outside of this folder.
RUN npx vite build

# This variant of nginx runs without root rights and listens on port 8080.
FROM nginxinc/nginx-unprivileged:1.30.6-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist /usr/share/nginx/html
