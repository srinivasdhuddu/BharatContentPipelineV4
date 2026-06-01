import { bootstrapApplication } from "@angular/platform-browser";
import { provideZonelessChangeDetection } from "@angular/core";
import { provideRouter } from "@angular/router";
import { provideHttpClient } from "@angular/common/http";

import { AppComponent } from "./app/app.component";
import { APP_ROUTES } from "./app/app.routes";

bootstrapApplication(AppComponent, {
  providers: [
    provideZonelessChangeDetection(),
    provideRouter(APP_ROUTES),
    // RCOS-L2 (KAN-350): /forge surface needs HTTP for /api/receipts snapshot.
    provideHttpClient()
  ]
}).catch((err) => {
  // Reason-trace: cinema.rcos.ux.bootstrap.failed
  // eslint-disable-next-line no-console
  console.error("cinema.rcos.ux.bootstrap.failed", err);
});
