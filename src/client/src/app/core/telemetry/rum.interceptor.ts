/**
 * OBS.8 — RUM HTTP interceptor.
 *
 * Stamps an outgoing `x-correlation-id` (re-using one from upstream if
 * present), measures wall-clock duration, and feeds an `api_call` event to
 * `RumService` on every response (success or error).
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap, finalize } from 'rxjs/operators';
import { RumService } from './rum.service';

export const rumInterceptor: HttpInterceptorFn = (req, next) => {
  const rum = inject(RumService);
  const start = performance.now();
  let status = 0;
  let correlationId = req.headers.get('x-correlation-id') ?? cryptoRandomId();

  const cloned = req.headers.has('x-correlation-id')
    ? req
    : req.clone({ setHeaders: { 'x-correlation-id': correlationId } });

  return next(cloned).pipe(
    tap({
      next: (event) => {
        // HttpResponse status arrives on the final emission.
        const anyEvent = event as { status?: number; headers?: { get(name: string): string | null } };
        if (typeof anyEvent.status === 'number') {
          status = anyEvent.status;
          const cid = anyEvent.headers?.get('x-correlation-id');
          if (cid) correlationId = cid;
        }
      },
      error: (err: { status?: number }) => {
        status = err?.status ?? 0;
      },
    }),
    finalize(() => {
      rum.record({
        kind: 'api_call',
        name: stripQuery(req.urlWithParams),
        durationMs: Math.round(performance.now() - start),
        status,
        correlationId,
        clientTimestamp: Date.now(),
      });
    }),
  );
};

function stripQuery(url: string): string {
  const i = url.indexOf('?');
  return i < 0 ? url : url.slice(0, i);
}

function cryptoRandomId(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) {
    return crypto.randomUUID();
  }
  return Math.random().toString(36).slice(2) + Date.now().toString(36);
}
