#!/usr/bin/env bash
# Fast build & deploy script for Phantom Barber PBS (<60s target)
# Usage:
#   EC2_HOST="ubuntu@<ec2-ip>" SSH_KEY="~/.ssh/pbs.pem" ./deploy/deploy.sh

set -euo pipefail

: "${EC2_HOST:?Set EC2_HOST (e.g. ubuntu@1.2.3.4)}"
SSH_KEY="${SSH_KEY:-$HOME/.ssh/id_rsa}"
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PUBLISH_DIR="$ROOT_DIR/.publish/pbs-api"

echo "[1/4] Building frontend (pbs-fe)..."
(cd "$ROOT_DIR/pbs-fe" && npm ci && npm run build)

echo "[2/4] Publishing backend (pbs-be Release)..."
rm -rf "$PUBLISH_DIR"
dotnet publish "$ROOT_DIR/pbs-be/Pbs.Api/Pbs.Api.csproj" -c Release -o "$PUBLISH_DIR"

echo "[3/4] Syncing artifacts to $EC2_HOST..."
RSYNC_SSH="ssh -i $SSH_KEY -o StrictHostKeyChecking=accept-new"
rsync -az --delete -e "$RSYNC_SSH" "$ROOT_DIR/pbs-fe/dist/" "$EC2_HOST:/tmp/pbs-fe-staging/"
rsync -az --delete -e "$RSYNC_SSH" "$PUBLISH_DIR/" "$EC2_HOST:/tmp/pbs-api-staging/"

echo "[4/4] Activating release & restarting pbs-api..."
ssh -i "$SSH_KEY" "$EC2_HOST" <<'EOF'
set -euo pipefail
sudo rsync -a --delete /tmp/pbs-fe-staging/ /var/www/pbs-fe/
sudo rsync -a --delete /tmp/pbs-api-staging/ /opt/pbs-api/
sudo chown -R www-data:www-data /var/www/pbs-fe /opt/pbs-api
sudo systemctl restart pbs-api
sudo systemctl is-active --quiet pbs-api
sudo nginx -t && sudo systemctl reload nginx
echo "Deploy complete: pbs-api is active."
EOF
