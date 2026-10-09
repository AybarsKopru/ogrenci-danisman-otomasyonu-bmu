FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# nginx'in kararlı (stable) sürüm hattı: yalnızca güvenlik ve hata düzeltmeleri alır
FROM nginxinc/nginx-unprivileged:1.30-alpine AS runtime
# Taban imaj yayımlandıktan sonra çıkan işletim sistemi güvenlik yamaları da alınır.
# curl çalışma anında kullanılmıyor; kaldırılınca saldırı yüzeyi ve taranacak paket sayısı azalır.
USER root
RUN apk upgrade --no-cache && apk del --no-cache curl
# Root olmayan kullanıcıyla çalış (imajda hazır gelen "nginx" kullanıcısı, UID 101)
USER 101
COPY nginx/default.conf /etc/nginx/conf.d/default.conf
COPY nginx/security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
