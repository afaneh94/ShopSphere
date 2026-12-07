import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, map, shareReplay, tap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, LoginRequest, RegisterRequest, User } from '../models/api.models';

const STORAGE_KEY = 'shopsphere.auth';

interface StoredSession {
  accessToken: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: User;
}

/**
 * Session state as signals. The access token is short-lived (15 min); the refresh token keeps the
 * session alive and is rotated by the API on every use. The session ends when the refresh token
 * expires, is revoked, or the user signs out.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly baseUrl = `${environment.apiUrl}/auth`;

  private readonly session = signal<StoredSession | null>(this.restoreSession());
  private refreshInFlight$: Observable<string> | null = null;

  readonly currentUser = computed(() => this.session()?.user ?? null);
  readonly isLoggedIn = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => this.currentUser()?.role === 'Admin');

  /** Current access token, possibly expired: the API answers 401 and the interceptor refreshes it. */
  accessToken(): string | null {
    return this.session()?.accessToken ?? null;
  }

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/login`, request).pipe(tap(res => this.storeSession(res)));
  }

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/register`, request).pipe(tap(res => this.storeSession(res)));
  }

  /**
   * Exchanges the refresh token for a new pair. Single-flight: concurrent callers (e.g. several requests
   * that all got a 401) share one HTTP call, because the API treats a second use of the same refresh
   * token as theft and revokes the whole session.
   */
  refresh(): Observable<string> {
    const refreshToken = this.session()?.refreshToken;
    if (!refreshToken) {
      return throwError(() => new Error('No refresh token available.'));
    }

    this.refreshInFlight$ ??= this.http
      .post<AuthResponse>(`${this.baseUrl}/refresh`, { refreshToken })
      .pipe(
        tap(res => this.storeSession(res)),
        map(res => res.accessToken),
        finalize(() => (this.refreshInFlight$ = null)),
        shareReplay({ bufferSize: 1, refCount: false })
      );
    return this.refreshInFlight$;
  }

  /** Revokes the session server-side (best effort) and clears it locally. */
  logout(redirect = true): void {
    const refreshToken = this.session()?.refreshToken;
    if (refreshToken) {
      this.http.post<void>(`${this.baseUrl}/logout`, { refreshToken }).subscribe({ error: () => undefined });
    }
    this.clearSession();
    if (redirect) void this.router.navigate(['/']);
  }

  private storeSession(res: AuthResponse): void {
    const session: StoredSession = {
      accessToken: res.accessToken,
      refreshToken: res.refreshToken,
      refreshTokenExpiresAt: res.refreshTokenExpiresAt,
      user: res.user
    };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this.session.set(session);
  }

  private clearSession(): void {
    localStorage.removeItem(STORAGE_KEY);
    this.session.set(null);
  }

  private restoreSession(): StoredSession | null {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) return null;
      const session = JSON.parse(raw) as Partial<StoredSession>;
      const valid = !!session.refreshToken && !!session.accessToken && !!session.user
        && new Date(session.refreshTokenExpiresAt ?? 0).getTime() > Date.now();
      return valid ? (session as StoredSession) : null;
    } catch {
      return null;
    }
  }
}
