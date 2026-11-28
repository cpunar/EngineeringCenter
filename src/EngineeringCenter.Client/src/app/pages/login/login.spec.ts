import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LoginComponent } from './login'; // <-- Fixed the import name

describe('LoginComponent', () => {
  let component: LoginComponent;
  let fixture: ComponentFixture<LoginComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LoginComponent] // <-- Fixed here too
    })
    .compileComponents();

    fixture = TestBed.createComponent(LoginComponent); // <-- And here
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});