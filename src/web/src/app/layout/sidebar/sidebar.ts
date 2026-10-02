import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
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
  protected readonly tools = inject(ToolsService);

  ngOnInit(): void {
    void this.spotify.refresh();
    void this.tools.refresh();
  }
}
