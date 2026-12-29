import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { messageOf } from '../../core/api-error';
import { AuthService } from '../../core/auth.service';
import { ThemeService } from '../../core/theme.service';
import { IconComponent } from '../../shared/icon';
import { LogoComponent } from '../../shared/logo';

const EMAIL_RX = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

@Component({
  selector: 'app-login',
  imports: [FormsModule, IconComponent, LogoComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly theme = inject(ThemeService);

  /** Bound from the query string by the router. */
  readonly next = input<string | undefined>();
  readonly expired = input<string | undefined>();

  protected readonly mode = signal<'login' | 'register'>('login');
  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly name = signal('');
  protected readonly showPw = signal(false);
  protected readonly busy = signal(false);
  protected readonly serverError = signal<string | null>(null);
  protected readonly submitted = signal(false);

  protected readonly emailError = computed(() =>
    !this.submitted() ? null : !EMAIL_RX.test(this.email().trim()) ? 'Enter a valid email address.' : null);
  protected readonly passwordError = computed(() =>
    !this.submitted() ? null
      : this.password().length === 0 ? 'Enter your password.'
      : this.mode() === 'register' && this.password().length < 8 ? 'Use at least 8 characters.' : null);

  protected setMode(m: 'login' | 'register') { this.mode.set(m); this.serverError.set(null); this.submitted.set(false); }

  protected async submit(ev: Event) {
    ev.preventDefault();
    this.submitted.set(true);
    this.serverError.set(null);
    if (this.emailError() || this.passwordError() || this.busy()) return;

    this.busy.set(true);
    try {
      const email = this.email().trim();
      if (this.mode() === 'register') await this.auth.register(email, this.password(), this.name().trim() || null);
      else await this.auth.login(email, this.password());
      const target = this.next();
      await this.router.navigateByUrl(target && target.startsWith('/') ? target : '/');
    } catch (e) {
      this.serverError.set(messageOf(e));
    } finally {
      this.busy.set(false);
    }
  }
}
