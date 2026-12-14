import { Injectable } from '@angular/core';
import { MdServerMessagesService } from '../../signalR/services/server-messages.service';
import { ThemeService } from '../../services/theme.service';

/**
 * The windows detached from the app: a whole document (toolbar) or one diagram alone (the diagram's bar).
 *
 * A detached window is a bare page served by the backend (`/api/mdexplorer/<path>?detached=true`), outside
 * Angular: it has no SignalR of its own. This service opens it and tells it when its document changed, on a
 * BroadcastChannel (windows of the same origin): the page listens in `diagram-detach.js` and loads itself again.
 * One channel for the Electron window and for the browser tab.
 */
@Injectable({ providedIn: 'root' })
export class DetachedWindowsService {
  private readonly channel: BroadcastChannel | null =
    typeof BroadcastChannel === 'function' ? new BroadcastChannel('mde-document-changed') : null;

  constructor(
    private serverMessages: MdServerMessagesService,
    private themeService: ThemeService
  ) {
    if (!this.channel) {
      console.error('[DetachedWindows] BroadcastChannel is not available: detached windows will not follow the changes of their document.');
    }
  }

  /**
   * Opens `relativePath` in its own window. With `diagram` (0-based position among the document's PlantUML
   * diagrams) the window shows that diagram alone, sized to the window.
   */
  open(relativePath: string, diagram?: number): void {
    const cleanPath = relativePath.replace(/\\/g, '/').replace(/^\/+/, '');
    const time = new Date().getTime() / 1000;
    const theme = this.themeService.getResolvedTheme();
    const connectionId = this.serverMessages.connectionId ?? '';
    const only = diagram === undefined ? '' : `&diagram=${diagram}`;
    const url = `${window.location.origin}/api/mdexplorer/${cleanPath}?time=${time}&ConnectionId=${connectionId}&source=detached&theme=${theme}&detached=true${only}`;

    const electronAPI = (window as any).electronAPI;
    if (electronAPI?.detachDocument) {
      // Desktop: a bare Electron window reusing the running backend.
      electronAPI.detachDocument(url);
    } else {
      // Browser: a new window/tab.
      window.open(url, '_blank');
    }
  }

  /** The document changed (its file, or one it shows): its detached windows draw it again. */
  documentChanged(relativePath: string): void {
    this.channel?.postMessage({ relativePath: relativePath.replace(/\\/g, '/').replace(/^\/+/, '') });
  }
}
