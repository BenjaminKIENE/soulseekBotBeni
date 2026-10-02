import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { ReviewService } from '../../core/services/review.service';
import { SoulseekService } from '../../core/services/soulseek.service';
import { SpotifyService } from '../../core/services/spotify.service';
import { ToolsService } from '../../core/services/tools.service';

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './sidebar.html',
  styleUrl: './sidebar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Sidebar implements OnInit {
  protected readonly spotify = inject(SpotifyService);
  protected readonly soulseek = inject(SoulseekService);
  protected readonly tools = inject(ToolsService);
  protected readonly review = inject(ReviewService);

  ngOnInit(): void {
    void this.spotify.refresh();
    void this.tools.refresh();
    this.soulseek.watch();
    void this.review.refreshCount();
  }
}
