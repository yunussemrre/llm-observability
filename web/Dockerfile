# Build context: web/
#   docker build -t llm-observability-web web

FROM node:24-alpine AS build
WORKDIR /app
ENV NEXT_TELEMETRY_DISABLED=1

# Install first: this layer is reused until the lock file changes.
COPY package.json package-lock.json .npmrc ./
RUN npm ci

COPY . .
# Next.js writes the /api rewrite target into the build output, so the address is fixed at BUILD time.
ARG API_BASE_URL=http://server:8080
ENV API_BASE_URL=$API_BASE_URL
RUN npm run build

FROM node:24-alpine
WORKDIR /app
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 HOSTNAME=0.0.0.0 PORT=3000

# Server components read the same address at runtime. Change it with the build argument, not only here.
ARG API_BASE_URL=http://server:8080
ENV API_BASE_URL=$API_BASE_URL

# "standalone" output: server.js plus only the node_modules it needs. Static files are copied separately.
COPY --from=build --chown=node:node /app/.next/standalone ./
COPY --from=build --chown=node:node /app/.next/static ./.next/static

USER node
EXPOSE 3000

HEALTHCHECK --interval=5s --timeout=3s --start-period=30s --retries=5 \
    CMD wget -q -O /dev/null http://127.0.0.1:3000/login || exit 1

CMD ["node", "server.js"]
