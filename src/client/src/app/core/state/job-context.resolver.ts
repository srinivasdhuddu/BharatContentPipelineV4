// UX.A.7 — Route data resolver wiring URL params into the JobContextStore.
//
// Wire onto any route under /lab/:jobId/:language or /studio/:jobId/:language:
//   { path: 'lab/editor/:jobId/:language', resolve: { _: jobContextResolver }, ... }
import { ResolveFn } from '@angular/router';
import { inject } from '@angular/core';
import { JobContextStore } from './job-context.signal';

export const jobContextResolver: ResolveFn<true> = (route) => {
  const store = inject(JobContextStore);
  const jobId = route.paramMap.get('jobId');
  const language = route.paramMap.get('language');
  store.setFromRoute(jobId, language);
  return true;
};
