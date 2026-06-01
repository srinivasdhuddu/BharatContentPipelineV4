import { Routes } from "@angular/router";

/**
 * Five top-level surfaces — locked by RCOS-v1 plan.
 * L0 ships only `/forge` as a hero placeholder. The rest are lazy
 * placeholders that route to a "future-surface" shell until their epic lands.
 */
export const APP_ROUTES: Routes = [
  { path: "", pathMatch: "full", redirectTo: "forge" },
  {
    path: "forge",
    loadComponent: () =>
      import("./forge/forge.surface").then((m) => m.ForgeSurface)
  },
  {
    path: "replay/:id",
    loadComponent: () =>
      import("./replay/replay.surface").then((m) => m.ReplaySurface),
    data: { surface: "replay", epic: "KAN-349" }
  },
  {
    path: "why",
    loadComponent: () =>
      import("./why/why.surface").then((m) => m.WhySurface),
    data: { surface: "why", epic: "KAN-346" }
  },
  {
    path: "world",
    loadComponent: () =>
      import("./world/world.surface").then((m) => m.WorldSurface),
    data: { surface: "world", epic: "KAN-348" }
  },
  {
    path: "reflect/:jobId",
    loadComponent: () =>
      import("./reflect/reflect.surface").then((m) => m.ReflectSurface),
    data: { surface: "reflect", epic: "KAN-366" }
  },
  {
    path: "regen/:jobId",
    loadComponent: () =>
      import("./regen/regen.surface").then((m) => m.RegenSurface),
    data: { surface: "regen", epic: "KAN-352" }
  },
  {
    path: "audit",
    loadComponent: () =>
      import("./shell/future.surface").then((m) => m.FutureSurface),
    data: { surface: "audit", epic: "KAN-360" }
  },
  { path: "**", redirectTo: "forge" }
];
