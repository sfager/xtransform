<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="html" doctype-public="-//W3C//DTD HTML 4.01//EN" doctype-system="http://www.w3.org/TR/html4/strict.dtd"/>
<xsl:template match="/"><html><head><title>T</title><script>if (a &lt; b &amp;&amp; c) x();</script></head><body><br/><hr class="x"/><input type="checkbox" checked="checked"/><p>a &amp; b &lt; c &#160; é</p><select><option selected="selected">1</option></select><xsl:value-of select="library/book[1]/title"/></body></html></xsl:template>
</xsl:stylesheet>
