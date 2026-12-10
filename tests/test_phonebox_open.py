import importlib.util
import json
import subprocess
import sys
import unittest
from pathlib import Path
from unittest.mock import patch


file = Path(__file__).resolve().parents[1] / 'integrations/phonebox/open_news.py'
spec = importlib.util.spec_from_file_location('open_news_household', file)
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


class OpenTests(unittest.TestCase):
    def test_only_public_links_are_accepted(self):
        self.assertEqual(mod.safe_url('https://www.eurogamer.es/noticia'), 'https://www.eurogamer.es/noticia')
        for value in ('file:///secret', 'https://user:pass@example.com/', 'http://127.0.0.1/admin',
                      'http://127.0.0.1./admin', 'https://localhost/', 'https://house.local/',
                      'https://house.local./', 'https://foo.localhost/', 'https://foo.localhost./',
                      'javascript:alert(1)', 'https://x.test:4443/'):
            self.assertIsNone(mod.safe_url(value), value)

    def test_valid_tap_opens_only_the_validated_link(self):
        result = subprocess.CompletedProcess([], 0, stdout=json.dumps({'url':'https://example.com/a'}).encode(), stderr=b'')
        with patch.object(sys, 'argv', [str(file), '7']), patch.object(mod.subprocess, 'run', return_value=result) as ssh, \
             patch.object(mod.os, 'startfile', create=True) as open_url, patch.object(mod.logging, 'basicConfig'), \
             patch.object(Path, 'read_text', return_value=json.dumps({'sshHost':'owner@example.test','container':'household-news'})):
            self.assertEqual(mod.main(), 0)
            open_url.assert_called_once_with('https://example.com/a')
            self.assertIn('phonebox-open 7', ssh.call_args.args[0][-1])
            self.assertFalse(ssh.call_args.kwargs.get('shell', False))

    def test_invalid_slot_never_executes(self):
        for slot in ('-1', '123;id', '268435456', '١'):
            with patch.object(sys, 'argv', [str(file), slot]), patch.object(mod.subprocess, 'run') as ssh, \
                 patch.object(mod.os, 'startfile', create=True), patch.object(mod.logging, 'basicConfig'):
                self.assertEqual(mod.main(), 1)
                ssh.assert_not_called()

    def test_remote_failure_never_opens(self):
        with patch.object(sys, 'argv', [str(file), '5']), \
             patch.object(mod.subprocess, 'run', side_effect=subprocess.CalledProcessError(2, 'ssh')), \
             patch.object(mod.os, 'startfile', create=True) as opened, patch.object(mod.logging, 'basicConfig'), \
             patch.object(Path, 'read_text', return_value=json.dumps({'sshHost':'owner@example.test','container':'household-news'})):
            self.assertEqual(mod.main(), 1)
            opened.assert_not_called()


if __name__ == '__main__':
    unittest.main()
