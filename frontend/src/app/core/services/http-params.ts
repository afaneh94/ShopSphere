import { HttpParams } from '@angular/common/http';

/** Builds HttpParams from an object, skipping null/undefined/empty values. */
export function toHttpParams(source: object): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(source)) {
    if (value === null || value === undefined || value === '') continue;
    params = params.set(key, String(value));
  }
  return params;
}
