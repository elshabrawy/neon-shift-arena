# Running the server on a VPS (24/7, no home PC needed)

Any small Linux VPS works (1 vCPU / 1 GB RAM is plenty): Hetzner, DigitalOcean, Contabo, AWS Lightsail…
Pick a region close to your players (e.g. Frankfurt or Bahrain/UAE for Egypt and the Gulf).

## 1. Install Docker (Ubuntu)
```bash
curl -fsSL https://get.docker.com | sh
```

## 2. Build and run
```bash
git clone <your repo> neon-shift && cd neon-shift
docker build -t neonshift-server .
docker run -d --name neonshift --restart unless-stopped -p 9050:9050/udp -v neonshift-data:/data neonshift-server
docker logs -f neonshift      # "Neon Shift server on UDP 9050"
```
Open **UDP 9050** in the VPS firewall (`ufw allow 9050/udp`, plus the provider's cloud firewall if it has one).

## 3. Move existing leaderboards (optional)
```bash
docker cp host/data/leaderboard.json neonshift:/data/leaderboard.json && docker restart neonshift
```

## 4. Point the game at it
Set `Settings.DefaultServer` in `client/Assets/_Project/Scripts/Settings.cs` to `your.vps.ip:9050`
(or a domain name pointing at it), then ship a new build. Players who typed a custom server keep theirs.

## Updating
```bash
git pull && docker build -t neonshift-server . && docker rm -f neonshift && \
docker run -d --name neonshift --restart unless-stopped -p 9050:9050/udp -v neonshift-data:/data neonshift-server
```
