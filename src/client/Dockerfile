# Build stage
FROM node:22-alpine AS build
WORKDIR /app

# Copy package files
COPY src/client/package*.json ./

# Install dependencies
RUN npm ci

# Copy source code
COPY src/client/ ./

# Build for production
RUN npm run build

# Production stage - nginx to serve static files
FROM nginx:alpine AS production

# Copy custom nginx config
COPY src/client/nginx.conf /etc/nginx/conf.d/default.conf

# Copy built files from build stage
COPY --from=build /app/dist/bharat-dashboard/browser /usr/share/nginx/html

# Expose port 80
EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]
