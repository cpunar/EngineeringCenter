import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private apiUrl = 'http://localhost:5202/api/auth';
  
  // This tracks if the user is logged in across the whole app
  private loggedIn = new BehaviorSubject<boolean>(this.hasToken());

  constructor(private http: HttpClient, private router: Router) {}

  login(credentials: any) {
    return this.http.post<any>(`${this.apiUrl}/login`, credentials);
  }

  saveToken(token: string, username: string, role: string, fullName: string, orgName?: string, perms: string[] = [], orgType?: string, modules: string[] = [], separate = false) {
    localStorage.setItem('token', token);
    localStorage.setItem('username', username);
    localStorage.setItem('role', role);
    localStorage.setItem('fullName', fullName ?? '');
    localStorage.setItem('orgName', orgName ?? '');
    localStorage.setItem('perms', JSON.stringify(perms ?? []));
    localStorage.setItem('orgType', orgType ?? '');
    localStorage.setItem('modules', JSON.stringify(modules ?? []));
    localStorage.setItem('separate', separate ? '1' : '0');
    this.loggedIn.next(true);
  }

  logout() {
    localStorage.removeItem('token');
    localStorage.removeItem('username');
    localStorage.removeItem('role');
    localStorage.removeItem('fullName');
    localStorage.removeItem('orgName');
    localStorage.removeItem('perms');
    localStorage.removeItem('orgType');
    localStorage.removeItem('modules');
    localStorage.removeItem('separate');
    this.loggedIn.next(false);
    this.router.navigate(['/login']);
  }

  isLoggedIn() {
    return this.loggedIn.asObservable();
  }

  private hasToken(): boolean {
    return !!localStorage.getItem('token');
  }

  getToken() {
    return localStorage.getItem('token');
  }
}