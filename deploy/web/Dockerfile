# Serves the WebGL build with nginx. The build itself comes from .github/workflows/deploy.yml, because the
# Unity Editor needs a license and more memory than the homelab server has to spare. Context: repository root.
FROM nginxinc/nginx-unprivileged:1-alpine
COPY deploy/web/nginx.conf /etc/nginx/conf.d/default.conf
COPY build/WebGL/gatan/ /usr/share/nginx/html/
