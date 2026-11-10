# Product OS web client

The Angular app provides the dashboard, workspace switcher, registers, import, and settings. See the [root README](../README.md) for the local Docker installation.

Run `npm ci`, `npm run build`, and `npm run test:ci` in this folder. For host-based UI development, `npm start` runs on `http://localhost:4200` and proxies API requests to `http://localhost:5080`. Run the API and PostgreSQL separately when using that path.
