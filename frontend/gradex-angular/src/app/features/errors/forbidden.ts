import { Component } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { StateMessage } from '../../shared/state-message';

@Component({
  selector: 'gx-forbidden', imports: [StateMessage, RouterLink, MatButton],
  template: `<gx-state icon="lock" heading="You do not have access to this page" message="Ask your administrator if you need it for your work."><a mat-stroked-button routerLink="/">Go to my home page</a></gx-state>`,
})
export class Forbidden {}
