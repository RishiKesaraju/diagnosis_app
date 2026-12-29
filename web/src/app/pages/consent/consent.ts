import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { IconComponent } from '../../shared/icon';
import { LogoComponent } from '../../shared/logo';

@Component({
  selector: 'app-consent',
  imports: [IconComponent, LogoComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './consent.html',
  styleUrl: './consent.css',
})
export class ConsentPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly next = input<string | undefined>();
  protected readonly agreed = signal(false);

  protected async cont() {
    if (!this.agreed()) return;
    this.auth.acceptConsent();
    const t = this.next();
    await this.router.navigateByUrl(t && t.startsWith('/') ? t : '/');
  }
}
