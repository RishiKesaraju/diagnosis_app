import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../../shared/icon';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page page-narrow">
      <div class="card card-pad-lg empty">
        <div class="art"><app-icon name="map-pin" [size]="36" /></div>
        <h1>Page not found</h1>
        <p class="muted">The page you're looking for doesn't exist, or it was moved.</p>
        <a routerLink="/" class="btn btn-primary">Back to home</a>
      </div>
    </div>`,
})
export class NotFoundPage {}
