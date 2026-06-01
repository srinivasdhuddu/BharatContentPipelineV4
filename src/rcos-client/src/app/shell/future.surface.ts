import { ChangeDetectionStrategy, Component, inject } from "@angular/core";
import { ActivatedRoute } from "@angular/router";
import { toSignal } from "@angular/core/rxjs-interop";
import { map } from "rxjs/operators";

/**
 * Placeholder shell for surfaces whose epic hasn't shipped yet.
 *
 * Each unfinished route renders this — honest, signed, dated. No fake UI.
 * Reason-trace: cinema.rcos.ux.future.<surface>.
 */
@Component({
  selector: "rcos-future",
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let data = routeData();
    <main
      class="min-h-screen flex flex-col items-center justify-center px-6"
      [attr.data-rcos-surface]="data.surface"
      [attr.data-rcos-trace]="'cinema.rcos.ux.future.' + data.surface"
    >
      <h1 class="text-3xl font-medium text-rcos-skin/90">
        /{{ data.surface }} — not built yet.
      </h1>
      <p class="mt-4 text-rcos-skin/60">
        Lands in
        <a
          class="text-rcos-pulse underline underline-offset-4"
          [href]="'https://bharatcontent.atlassian.net/browse/' + data.epic"
          target="_blank"
          rel="noopener"
        >{{ data.epic }}</a>.
      </p>
    </main>
  `
})
export class FutureSurface {
  private readonly route = inject(ActivatedRoute);

  protected readonly routeData = toSignal(
    this.route.data.pipe(
      map((d) => ({
        surface: (d["surface"] as string) ?? "unknown",
        epic: (d["epic"] as string) ?? "KAN-?"
      }))
    ),
    { initialValue: { surface: "unknown", epic: "KAN-?" } }
  );
}
