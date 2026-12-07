# ShopSphere web (Angular 19)

The storefront and admin panel for ShopSphere. See the [root README](../README.md) for the full project overview.

```bash
npm install
npm start        # http://localhost:4202  (expects the API on http://localhost:5102)
npm run build    # production build into dist/shopsphere
```

- Standalone components, signals (`CartService`, `AuthService`) and the new control flow syntax
- Functional HTTP interceptors: JWT attachment, and turning ProblemDetails errors into snackbars
- Functional guards: `authGuard`, `roleGuard('Admin')`, `guestGuard`
- Lazy-loaded feature routes. The admin area (`features/admin`) is its own chunk and registers Chart.js
