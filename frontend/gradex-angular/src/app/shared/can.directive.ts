import { Directive, TemplateRef, ViewContainerRef, effect, inject, input } from '@angular/core';
import { AuthService } from '../core/auth/auth.service';
import { Permission } from '../core/auth/permissions';

/** Renders its content only for users holding the permission: <button *gxCan="P.usersCreate">. */
@Directive({ selector: '[gxCan]' })
export class Can {
  readonly gxCan = input.required<Permission>();

  constructor() {
    const auth = inject(AuthService), view = inject(ViewContainerRef), template = inject(TemplateRef);
    effect(() => {
      const allowed = auth.can(this.gxCan());
      if (allowed && view.length === 0) view.createEmbeddedView(template);
      else if (!allowed) view.clear();
    });
  }
}
