const ADMIN_SESSION_STORAGE_KEY = "quixada_rentals_admin_key";

export function readStoredAdminKey(): string | null {
  if (typeof window === "undefined") {
    return null;
  }

  try {
    const stored = window.sessionStorage.getItem(ADMIN_SESSION_STORAGE_KEY);
    return stored && stored.trim() ? stored.trim() : null;
  } catch {
    return null;
  }
}

export function saveStoredAdminKey(key: string): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.sessionStorage.setItem(ADMIN_SESSION_STORAGE_KEY, key.trim());
  } catch {
    // Ignora falhas de acesso ao sessionStorage em navegadores restritos.
  }
}

export function clearStoredAdminKey(): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.sessionStorage.removeItem(ADMIN_SESSION_STORAGE_KEY);
  } catch {
    // Ignora falhas de acesso ao sessionStorage.
  }
}
