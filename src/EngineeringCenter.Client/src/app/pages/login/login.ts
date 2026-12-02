import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { session } from '../../services/session';
import { AuthService } from  '../../services/auth.services';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class LoginComponent {
  username = '';
  password = '';
  errorMessage = '';
  loading = false;

  constructor(private authService: AuthService, private router: Router) {}

  onLogin() {
    if (!this.username || !this.password || this.loading) return;
    this.loading = true;
    this.errorMessage = '';

    this.authService.login({ username: this.username, password: this.password }).subscribe({
      next: (response) => {
        this.authService.saveToken(response.token, response.username, response.role, response.fullName, response.organizationName, response.permissions, response.organizationType, response.modules, response.separateDuties);
        this.router.navigate([session.home]);
      },
      error: (err) => {
        this.loading = false;
        this.errorMessage = err?.error?.message || 'اسم المستخدم أو كلمة المرور غير صحيحة';
      }
    });
  }
}
