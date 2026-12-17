import { Component } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { StateMessage } from '../../shared/state-message';

@Component({
  selector: 'gx-not-found', imports: [StateMessage, RouterLink, MatButton],
  template: `<gx-state icon="explore_off" heading="Page not found" message="The address may be mistyped, or the page may have moved."><a mat-stroked-button routerLink="/">Go to my home page</a></gx-state>`,
})
export class NotFound {}
