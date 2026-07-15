import {
  Component,
  signal,
  inject,
  ViewChild,
  ElementRef,
  AfterViewChecked
} from '@angular/core';
import { ChatService, Message } from '../services/chat.service';
import { MarkdownPipe } from '../pipes/markdown.pipe';
import { Subscription } from 'rxjs';

@Component({
  selector: 'app-chat',
  imports: [MarkdownPipe],
  templateUrl: './chat.html',
  styleUrl: './chat.scss'
})
export class Chat implements AfterViewChecked {
  private chatService = inject(ChatService);

  @ViewChild('messagesContainer') messagesContainer!: ElementRef<HTMLDivElement>;
  @ViewChild('textarea') textarea!: ElementRef<HTMLTextAreaElement>;

  messages  = signal<Message[]>([]);
  inputText = signal('');
  isLoading = signal(false);

  private shouldScroll = false;
  private streamSub?: Subscription;

  ngAfterViewChecked() {
    if (this.shouldScroll) {
      this.scrollToBottom();
      this.shouldScroll = false;
    }
  }

  private scrollToBottom() {
    const el = this.messagesContainer?.nativeElement;
    if (el) el.scrollTop = el.scrollHeight;
  }

  onInput(event: Event) {
    const el = event.target as HTMLTextAreaElement;
    this.inputText.set(el.value);
    el.style.height = 'auto';
    el.style.height = Math.min(el.scrollHeight, 180) + 'px';
  }

  onKeydown(event: KeyboardEvent) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.send();
    }
  }

  send() {
    const text = this.inputText().trim();
    if (!text || this.isLoading()) return;

    this.messages.update(msgs => [
      ...msgs,
      { role: 'user', content: text },
      { role: 'assistant', content: '' }
    ]);
    this.inputText.set('');
    this.isLoading.set(true);
    this.shouldScroll = true;

    if (this.textarea?.nativeElement)
      this.textarea.nativeElement.style.height = 'auto';

    const historial = this.messages().slice(0, -1);

    this.streamSub = this.chatService.sendStream(historial).subscribe({
      next: (chunk) => {
        this.messages.update(msgs => {
          const updated = [...msgs];
          const last = updated[updated.length - 1];
          updated[updated.length - 1] = { ...last, content: last.content + chunk };
          return updated;
        });
        this.shouldScroll = true;
      },
      complete: () => this.isLoading.set(false),
      error: () => {
        this.messages.update(msgs => {
          const updated = [...msgs];
          updated[updated.length - 1] = {
            role: 'assistant',
            content: 'No se pudo conectar con el asistente. Verifica que el servidor esté en línea.'
          };
          return updated;
        });
        this.isLoading.set(false);
      }
    });
  }
}
