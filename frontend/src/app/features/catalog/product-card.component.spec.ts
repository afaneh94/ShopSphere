import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Product } from '../../core/models/api.models';
import { product } from '../../../testing/fixtures';
import { ProductCardComponent } from './product-card.component';

describe('ProductCardComponent', () => {
  let fixture: ComponentFixture<ProductCardComponent>;

  function render(p: Product): HTMLElement {
    TestBed.configureTestingModule({ imports: [ProductCardComponent], providers: [provideRouter([])] });
    fixture = TestBed.createComponent(ProductCardComponent);
    fixture.componentRef.setInput('product', p);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('renders name, price and a low-stock hint', () => {
    const el = render(product({ stock: 3 }));

    expect(el.querySelector('.name')?.textContent).toContain('Mechanical Keyboard');
    expect(el.querySelector('.price')?.textContent).toContain('$89.50');
    expect(el.querySelector('.stock.low')?.textContent).toContain('Only 3 left');
  });

  it('emits the product when "Add to cart" is clicked', () => {
    const el = render(product());
    const emitted: Product[] = [];
    fixture.componentInstance.addToCart.subscribe(p => emitted.push(p));

    el.querySelector<HTMLButtonElement>('button')!.click();

    expect(emitted.map(p => p.id)).toEqual([7]);
  });

  it('disables the button when out of stock', () => {
    const el = render(product({ stock: 0 }));

    expect(el.querySelector<HTMLButtonElement>('button')!.disabled).toBeTrue();
    expect(el.querySelector('.stock.out')).not.toBeNull();
  });
});
