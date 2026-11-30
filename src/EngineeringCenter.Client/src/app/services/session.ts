// Who is logged in and what are they allowed to see (read from localStorage).
export const session = {
  get role(): string { return localStorage.getItem('role') ?? ''; },
  get isAdmin(): boolean { return this.role === 'Admin'; },
  get perms(): string[] {
    try { return JSON.parse(localStorage.getItem('perms') ?? '[]'); } catch { return []; }
  },
  has(p: string): boolean { return this.isAdmin || this.perms.includes(p); }
};
