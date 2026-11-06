import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SetupService } from '../../core/services/setup.service';

@Component({
  selector: 'app-setup-checklist',
  imports: [RouterLink],
  templateUrl: './setup-checklist.html',
  styleUrl: './setup-checklist.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetupChecklist implements OnInit {
  protected readonly setup = inject(SetupService);

  ngOnInit(): void {
    void this.setup.load();
  }
}
