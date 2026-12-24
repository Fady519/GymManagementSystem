#!/usr/bin/env bash
# One-time preparation of a fresh Ubuntu 24.04 server. Run as root, from the cloned repository:
#   sudo bash deploy/server-setup.sh
# Installs: updates + automatic security updates, firewall (22/80/443), fail2ban, swap, Docker, rclone,
# Cairo time zone, Docker log limits, and the nightly backup in cron.
set -euo pipefail
[[ $EUID -eq 0 ]] || { echo "Run as root: sudo bash $0"; exit 1; }
deploy_dir="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
source "$deploy_dir/lib.sh"

info "System updates"
export DEBIAN_FRONTEND=noninteractive
apt-get update -q
apt-get -y -q upgrade
apt-get install -y -q ca-certificates curl git gnupg ufw fail2ban unattended-upgrades rclone openssl
dpkg-reconfigure -f noninteractive unattended-upgrades

info "Time zone"
timedatectl set-timezone Africa/Cairo

info "Firewall"
ufw default deny incoming
ufw default allow outgoing
ufw allow OpenSSH
ufw allow 80/tcp
ufw allow 443/tcp
ufw allow 443/udp
ufw --force enable
systemctl enable --now fail2ban

info "Swap (2 GB)"
if ! grep -q /swapfile <<< "$(swapon --show)"; then
  fallocate -l 2G /swapfile && chmod 600 /swapfile && mkswap /swapfile > /dev/null && swapon /swapfile
  grep -q '^/swapfile' /etc/fstab || echo '/swapfile none swap sw 0 0' >> /etc/fstab
  sysctl -w vm.swappiness=10 > /dev/null
  echo 'vm.swappiness=10' > /etc/sysctl.d/99-swappiness.conf
fi

info "Docker"
if ! command -v docker > /dev/null; then
  install -m 0755 -d /etc/apt/keyrings
  curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
  chmod a+r /etc/apt/keyrings/docker.asc
  # shellcheck disable=SC1091
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
    > /etc/apt/sources.list.d/docker.list
  apt-get update -q
  apt-get install -y -q docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
fi
# Container logs: at most 3 x 20 MB per container, so the disk never fills with logs.
if [[ ! -f /etc/docker/daemon.json ]]; then
  printf '{\n  "log-driver": "json-file",\n  "log-opts": { "max-size": "20m", "max-file": "3" }\n}\n' > /etc/docker/daemon.json
  systemctl restart docker
fi
systemctl enable --now docker

info "SSH"
if [[ -s /root/.ssh/authorized_keys ]] || compgen -G "/home/*/.ssh/authorized_keys" > /dev/null; then
  printf 'PasswordAuthentication no\nKbdInteractiveAuthentication no\nPermitRootLogin prohibit-password\n' \
    > /etc/ssh/sshd_config.d/99-hardening.conf
  systemctl reload ssh || systemctl reload sshd || true
  ok "Password logins turned off (SSH keys only)"
else
  warn "No SSH key found: password logins left ON. Add your key, then run this script again."
fi

info "Nightly backup at 03:30"
chmod +x "$deploy_dir"/*.sh
echo "30 3 * * * root $deploy_dir/backup.sh >> /var/log/gym-backup.log 2>&1" > /etc/cron.d/gym-backup
chmod 644 /etc/cron.d/gym-backup
printf '/var/log/gym-backup.log {\n  weekly\n  rotate 8\n  compress\n  missingok\n  notifempty\n}\n' > /etc/logrotate.d/gym-backup

ok "Server ready. Next: cd $deploy_dir && ./deploy.sh"
