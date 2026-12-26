import { DestroyRef, Directive, ElementRef, inject, output } from '@angular/core';

/**
 * Tells when its element comes near the viewport, as the page is scrolled down to it, and again while it stays there
 * once what the telling brought is shown.
 */
@Directive({ selector: '[appInView]' })
export class InView {
  readonly appInView = output<void>();

  constructor() {
    const element = inject<ElementRef<HTMLElement>>(ElementRef);
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some(({ isIntersecting }) => isIntersecting)) {
          this.appInView.emit();
          // Observing anew tells again on the next frame if the element is still near the viewport.
          observer.unobserve(element.nativeElement);
          observer.observe(element.nativeElement);
        }
      },
      { rootMargin: '400px' },
    );
    observer.observe(element.nativeElement);
    inject(DestroyRef).onDestroy(() => observer.disconnect());
  }
}
