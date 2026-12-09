
# Puffi Frontend

Puffi is the React + TypeScript storefront for GiftCard System, featuring a responsive Liquid Glass UI.

## Features

- Gift card catalog with 12 custom SVG designs
- Authentication and shopping cart
- Checkout and simulated payments
- Gift card collection and loyalty points
- Admin product management

## Development

Start the backend from the repository root:

```bash
dotnet run --project src/Api --launch-profile http
```

Start the frontend in a second terminal:

```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:5173.

Vite automatically proxies `/api` requests to `http://localhost:5289`.

## Production Build

From the repository root:

```bash
cd frontend
npm run build
cd ..
python3 scripts/enable-puffi-static.py
dotnet run --project src/Api --launch-profile http
```

The build generates static files in `src/Api/wwwroot`, allowing ASP.NET Core to serve Puffi at http://localhost:5289.

## Demo Catalog

The Development environment automatically creates the 12 Puffi sample products when their bootstrap code is installed.

Product illustrations are stored in `frontend/public/cards/` and selected by product name.

## Notes

- The frontend uses the existing ASP.NET Core APIs.
- Real purchases require a running backend.
- Payments use a simulated gateway.
