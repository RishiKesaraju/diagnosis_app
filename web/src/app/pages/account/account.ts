import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { ConfirmService } from '../../core/confirm.service';
import { messageOf } from '../../core/api-error';
import { HealthService } from '../../core/health.service';
import { ImageService } from '../../core/image.service';
import { ThemeMode, ThemeService } from '../../core/theme.service';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon';

@Component({
  selector: 'app-account',
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account.html',
  styleUrl: './account.css',
})
export class AccountPage {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly healthSvc = inject(HealthService);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  private readonly images = inject(ImageService);

  protected readonly modes: ReadonlyArray<{ id: ThemeMode; label: string; icon: string }> = [
    { id: 'system', label: 'System', icon: 'sliders' }, { id: 'light', label: 'Light', icon: 'sun' }, { id: 'dark', label: 'Dark', icon: 'moon' },
  ];

  constructor() { void this.healthSvc.load(true); }

  protected signOut() { this.images.clear(); this.auth.logout(); void this.router.navigateByUrl('/login'); }

  protected async deleteAccount() {
    const ok = await this.confirm.ask({
      title: 'Delete your account?', danger: true, confirmText: 'Delete everything', requireText: 'DELETE',
      message: 'This permanently deletes your account and every wound, photo, measurement and chat. It cannot be undone.',
    });
    if (!ok) return;
    try { this.images.clear(); await this.auth.deleteAccount(); this.toast.ok('Your account and data were deleted.'); }
    catch (e) { this.toast.error(messageOf(e)); }
  }
}
