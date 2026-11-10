import { Component, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { TableModule } from 'primeng/table';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { IdentityService } from '../../core/identity.service';
import { ImportReport } from '../../core/models';

/**
 * Re-runnable workbook import (spec §5.4). Admin-only: uploads a Product
 * OS .xlsx and shows the reconciliation report (inserted/updated/skipped per
 * register, unresolved owners, warnings). Idempotent server-side, so re-running
 * a refreshed workbook is safe.
 */
@Component({
  selector: 'app-import',
  imports: [TableModule],
  templateUrl: './import.html'
})
export class Import {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);
  private readonly identity = inject(IdentityService);

  protected readonly isAdmin = this.identity.isAdmin;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly report = signal<ImportReport | null>(null);
  protected readonly fileName = signal<string | null>(null);

  protected onFile(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    this.fileName.set(file.name);
    this.error.set(null);
    this.report.set(null);
    this.busy.set(true);

    this.api.importWorkbook(file).subscribe({
      next: async (report) => {
        this.report.set(report);
        this.busy.set(false);
        // Registers/people may have changed — refresh the cached registry.
        await this.registry.reload();
        input.value = '';
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(
          err.status === 403
            ? 'Importing the workbook requires the Admin role.'
            : 'Import failed. Check the file is a valid Product OS workbook and the API is running.'
        );
        this.busy.set(false);
        input.value = '';
      }
    });
  }
}
