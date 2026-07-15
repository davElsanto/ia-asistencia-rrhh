import {
  Component,
  signal,
  inject,
  ViewChild,
  ElementRef,
  AfterViewChecked
} from '@angular/core';
import { ChatService, Message } from '../services/chat.service';

@Component({
  selector: 'app-chat',
  imports: [],
  templateUrl: './chat.html',
  styleUrl: './chat.scss'
})
export class Chat implements AfterViewChecked {
  private chatService = inject(ChatService);

  @ViewChild('messagesContainer') messagesContainer!: ElementRef<HTMLDivElement>;
  @ViewChild('textarea') textarea!: ElementRef<HTMLTextAreaElement>;

  messages = signal<Message[]>([]);
  inputText = signal('');
  isLoading = signal(false);

  private shouldScroll = false;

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

    const userMsg: Message = { role: 'user', content: text };
    this.messages.update(msgs => [...msgs, userMsg]);
    this.inputText.set('');
    this.isLoading.set(true);
    this.shouldScroll = true;

    if (this.textarea?.nativeElement) {
      this.textarea.nativeElement.style.height = 'auto';
    }

    this.chatService.send(this.messages()).subscribe({
      next: (res) => {
        this.messages.update(msgs => [
          ...msgs,
          { role: 'assistant', content: res.message.content }
        ]);
        this.isLoading.set(false);
        this.shouldScroll = true;
      },
      error: () => {
        this.messages.update(msgs => [
          ...msgs,
          { role: 'assistant', content: 'No se pudo conectar con el asistente. Verifica que el servidor esté en línea.' }
        ]);
        this.isLoading.set(false);
        this.shouldScroll = true;
      }
    });
  }
}
