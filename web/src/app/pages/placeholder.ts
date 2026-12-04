import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';

@Component({
  selector: 'app-placeholder',
  template: `
    <section class="card">
      <h1>{{ title() }}</h1>
      <p>{{ note() }}</p>
    </section>
  `,
})
export class PlaceholderPage {
  private readonly data = toSignal(inject(ActivatedRoute).data);
  readonly title = () => (this.data()?.['title'] as string) ?? '';
  readonly note = () => (this.data()?.['note'] as string) ?? '';
}
