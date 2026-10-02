import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** Interrupteur on/off accessible (rôle switch). */
@Component({
  selector: 'app-toggle',
  templateUrl: './toggle.html',
  styleUrl: './toggle.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Toggle {
  readonly checked = input.required<boolean>();
  readonly label = input.required<string>();
  readonly toggled = output<void>();
}
